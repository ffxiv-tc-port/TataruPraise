using System;
using BattalionRow = Lumina.Excel.Sheets.Battalion;

namespace TataruPraise.Core;

/// <summary>PvP 警示這一場判不判得出敵我。</summary>
public enum PvpJudgeState
{
    /// <summary>這次載入還沒在 PvP 裡檢查過。</summary>
    NotChecked = 0,

    /// <summary>判得出：遊戲 Battalion 表＋敵對旗標。</summary>
    Ok = 1,

    /// <summary>判不出，那一場兩條 PvP 警示停用。</summary>
    Disabled = 2,
}

/// <summary>
/// 遊戲的 Battalion 表：列＝自己的 Battalion、欄＝對方的，true＝互相敵對。
/// </summary>
/// <remarks>
/// Battalion 判敵我與 TCToolbox FrontlineBirdsEye 同源，改一邊要 grep 另一邊（符號 CharacterData.Battalion、LooksLikeFrontline）。
/// 不只靠 <c>StatusFlags.Hostile</c>：那個旗標在台服前線對敵隊玩家全部是 false。
/// </remarks>
public sealed class BattalionTable
{
    private const int Columns = 15;

    private readonly bool?[] cells = new bool?[Columns * Columns];

    private void Set(int self, int other, bool hostile)
    {
        if ((uint)self < Columns && (uint)other < Columns)
            cells[(self * Columns) + other] = hostile;
    }

    /// <returns>null＝表外或那格沒載入。</returns>
    public bool? Hostile(byte self, byte other) =>
        self < Columns && other < Columns ? cells[(self * Columns) + other] : null;

    /// <summary>三隊（0..2）彼此敵對、對自己友好；不符＝讀到的不是預期的表，不拿來判敵我。</summary>
    public bool LooksLikeFrontline()
    {
        for (byte a = 0; a < 3; a++)
        {
            for (byte b = 0; b < 3; b++)
            {
                if (Hostile(a, b) != (a != b))
                    return false;
            }
        }

        return true;
    }

    /// <summary>讀遊戲的 Battalion 表；讀不到或格式不符回 null，<paramref name="reason"/> 寫原因。</summary>
    public static BattalionTable? TryLoad(out string reason)
    {
        try
        {
            var sheet = Svc.Data.GetExcelSheet<BattalionRow>();
            var table = new BattalionTable();
            foreach (var row in sheet)
            {
                for (var c = 0; c < Columns; c++)
                    table.Set((int)row.RowId, c, Column(row, c));
            }

            if (!table.LooksLikeFrontline())
            {
                reason = $"Battalion 表的內容不是預期的三隊互相敵對（{sheet.Count} 列）";
                return null;
            }

            reason = string.Empty;
            return table;
        }
        catch (Exception ex)
        {
            reason = $"讀不到 Battalion 表（{ex.Message}）";
            return null;
        }
    }

    private static bool Column(in BattalionRow r, int c) => c switch
    {
        0 => r.Unknown0,
        1 => r.Unknown1,
        2 => r.Unknown2,
        3 => r.Unknown3,
        4 => r.Unknown4,
        5 => r.Unknown5,
        6 => r.Unknown6,
        7 => r.Unknown7,
        8 => r.Unknown8,
        9 => r.Unknown9,
        10 => r.Unknown10,
        11 => r.Unknown11,
        12 => r.Unknown12,
        13 => r.Unknown13,
        14 => r.Unknown14,
        _ => false,
    };
}
