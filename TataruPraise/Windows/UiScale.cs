using Dalamud.Bindings.ImGui;

namespace TataruPraise.Windows;

/// <summary>
/// 寫死的設計像素依目前字級換算：值 × <c>ImGui.GetFontSize()</c> ÷ Dalamud 出廠字級 16px。
/// <c>GetFontSize()</c> 已含全域縮放，所以不再乘 GlobalScale。只在繪製期間呼叫；負值（-1＝填滿）與 0 不要傳進來。
/// </summary>
internal static class UiScale
{
    // 不用 UiBuilder.DefaultFontSizePx：那是使用者改過的字級，當分母會抵銷放大。
    private const float FactoryFontSizePx = 16f;

    public static float Px(float designPixels) => designPixels * ImGui.GetFontSize() / FactoryFontSizePx;
}
