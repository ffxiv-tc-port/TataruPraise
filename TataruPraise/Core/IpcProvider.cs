using System;
using System.Collections.Generic;
using Dalamud.Plugin.Ipc;

namespace TataruPraise.Core;

/// <summary>
/// 對外的 IPC 端點（Dalamud 原生 <see cref="ICallGateProvider{T1, TRet}"/>，不引 ECommons）。
/// </summary>
/// <remarks>
/// 契約名逐字寫在 <see cref="IpcContract"/>。🔴 名字定了就不能改，改名＝呼叫端靜默斷線。
/// <para>
/// 🔴 每個回呼都自己吃掉例外：IPC 的實作是在<b>呼叫端的執行緒</b>上跑的，這裡漏出去的例外會炸到別人的外掛裡。
/// </para>
/// </remarks>
public sealed class IpcProvider : IDisposable
{
    private readonly ICallGateProvider<string, bool> speak;
    private readonly ICallGateProvider<string, bool> praise;
    private readonly ICallGateProvider<bool> isAvailable;
    private readonly ICallGateProvider<string, bool> isAvailableFor;

    /// <summary>
    /// 已經為哪些「未知情境」印過警告（每個情境只印一次）。
    /// </summary>
    /// <remarks>
    /// 🔴 呼叫端很可能在自己的迴圈裡叫 <c>IsAvailableFor</c>／<c>Praise</c>，鍵名打錯就會每秒洗一行 log——
    /// 而記錄檔是使用者事後唯一的診斷來源。印一次就夠了：訊息本身講的是設定問題，不是狀態。
    /// <para>
    /// 🔴 這個集合會被<b>呼叫端的執行緒</b>碰到（IPC 的實作是在對方的執行緒上跑的），所以要上鎖。
    /// </para>
    /// </remarks>
    private readonly HashSet<string> warnedUnknownCategories = new(StringComparer.Ordinal);

    private readonly object warnGate = new();

    public IpcProvider(PraiseService service)
    {
        speak = Svc.PluginInterface.GetIpcProvider<string, bool>(IpcContract.Speak);
        praise = Svc.PluginInterface.GetIpcProvider<string, bool>(IpcContract.Praise);
        isAvailable = Svc.PluginInterface.GetIpcProvider<bool>(IpcContract.IsAvailable);
        isAvailableFor = Svc.PluginInterface.GetIpcProvider<string, bool>(IpcContract.IsAvailableFor);

        speak.RegisterFunc(Guarded("Speak", service.Speak));
        praise.RegisterFunc(Guarded("Praise", category => IsKnown(service, category, "Praise") && service.Praise(category)));

        isAvailable.RegisterFunc(() =>
        {
            try
            {
                return service.IsAvailable();
            }
            catch (Exception ex)
            {
                Svc.Log.Information($"[TataruPraise] IPC IsAvailable 失敗：{ex.Message}");
                return false;
            }
        });

        // 這裡也要印未知情境：消費端一律先問這個端點、回 false 就早退，走不到 Praise。
        isAvailableFor.RegisterFunc(Guarded(
            "IsAvailableFor",
            category => IsKnown(service, category, "IsAvailableFor") && service.IsAvailableFor(category)));

        Svc.Log.Information(
            $"[TataruPraise] IPC 已註冊：{IpcContract.Speak}、{IpcContract.Praise}、"
            + $"{IpcContract.IsAvailable}、{IpcContract.IsAvailableFor}");
    }

    /// <summary>端點實作的最外層：例外只記 log、回 false，不漏進呼叫端的插件。</summary>
    private static Func<string, bool> Guarded(string endpoint, Func<string, bool> body) => arg =>
    {
        try
        {
            return body(arg);
        }
        catch (Exception ex)
        {
            Svc.Log.Information($"[TataruPraise] IPC {endpoint} 失敗：{ex.Message}");
            return false;
        }
    };

    /// <summary>情境存在嗎；不存在就提醒一次。</summary>
    /// <remarks>
    /// 🔴 未知情境要跟「有情境但這次沒出聲」分得開：對呼叫端都是 false，
    /// 但前者是鍵名打錯／使用者還沒建那個情境，永遠不會好。
    /// </remarks>
    private bool IsKnown(PraiseService service, string category, string endpoint)
    {
        if (service.HasCategory(category)) return true;
        WarnUnknownCategoryOnce(category, endpoint);
        return false;
    }

    /// <summary>對一個沒見過的情境印一次 Information（之後同一個情境不再印）。</summary>
    /// <param name="category">呼叫端送進來的情境鍵名。</param>
    /// <param name="endpoint">是哪一個端點收到的，只寫進訊息裡（<c>Praise</c>／<c>IsAvailableFor</c>）。</param>
    /// <remarks>
    /// 📌 兩個端點共用同一個 <see cref="warnedUnknownCategories"/>：同一個鍵名只印一次，
    /// 先撞到的那個端點寫下訊息，之後另一個端點再撞到也不會重印。
    /// </remarks>
    private void WarnUnknownCategoryOnce(string? category, string endpoint)
    {
        var name = category ?? string.Empty;

        bool first;
        lock (warnGate) first = warnedUnknownCategories.Add(name);
        if (!first) return;

        Svc.Log.Information(
            $"[TataruPraise] IPC {endpoint} 收到未知情境「{name}」，一律回 false。"
            + "請在設定視窗「短句」分頁的「進階」按「新增情境」建立同名情境，再打一句短句並合成語音。"
            + "（同一個情境只提醒這一次。）");
    }

    public void Dispose()
    {
        // 🔴 註銷不要有任何前置條件判斷：這四個欄位都是建構子裡直接指派的，不會是 null；
        //    例外個別吞掉（一個失敗不擋其他的註銷）。
        try { speak.UnregisterFunc(); } catch (Exception ex) { Svc.Log.Information($"[TataruPraise] 註銷 Speak 失敗：{ex.Message}"); }
        try { praise.UnregisterFunc(); } catch (Exception ex) { Svc.Log.Information($"[TataruPraise] 註銷 Praise 失敗：{ex.Message}"); }
        try { isAvailable.UnregisterFunc(); } catch (Exception ex) { Svc.Log.Information($"[TataruPraise] 註銷 IsAvailable 失敗：{ex.Message}"); }
        try { isAvailableFor.UnregisterFunc(); } catch (Exception ex) { Svc.Log.Information($"[TataruPraise] 註銷 IsAvailableFor 失敗：{ex.Message}"); }
    }
}
