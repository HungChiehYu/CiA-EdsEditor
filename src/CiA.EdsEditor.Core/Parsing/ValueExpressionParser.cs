using System;
using System.Globalization;
using CiA.EdsEditor.Core.Models;

namespace CiA.EdsEditor.Core.Parsing;

/// <summary>
/// CiA 306 數值表達式解析與資料型別值域驗證器（支援 $NODEID+offset、0x / $ 十六進位、十進位與浮點數）
/// </summary>
public static class ValueExpressionParser
{
    public static bool TryEvaluateUInt64(string? raw, byte sampleNodeId, out ulong value, out string? error)
    {
        value = 0;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "數值不可為空";
            return false;
        }

        string expr = raw.Trim();
        if (expr.Contains("$NODEID", StringComparison.OrdinalIgnoreCase))
        {
            return TryEvaluateNodeIdExpression(expr, sampleNodeId, out value, out error);
        }

        if (TryParseRawUInt64(expr, out value))
        {
            return true;
        }

        error = $"無法解析無號整數表達式: '{raw}'";
        return false;
    }

    public static bool TryEvaluateInt64(string? raw, byte sampleNodeId, out long value, out string? error)
    {
        value = 0;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "數值不可為空";
            return false;
        }

        string expr = raw.Trim();
        if (expr.Contains("$NODEID", StringComparison.OrdinalIgnoreCase))
        {
            if (TryEvaluateNodeIdExpression(expr, sampleNodeId, out ulong uVal, out error))
            {
                if (uVal <= long.MaxValue)
                {
                    value = (long)uVal;
                    return true;
                }
                error = $"數值 '{raw}' 超出 64-bit 有號整數上限";
                return false;
            }
            return false;
        }

        if (TryParseRawInt64(expr, out value))
        {
            return true;
        }

        error = $"無法解析有號整數表達式: '{raw}'";
        return false;
    }

    public static bool TryEvaluateDouble(string? raw, out double value, out string? error)
    {
        value = 0;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "浮點數值不可為空";
            return false;
        }

        string trimmed = raw.Trim();
        if (double.TryParse(trimmed, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                error = $"浮點數值 '{raw}' 非有限數";
                return false;
            }
            return true;
        }

        error = $"無法解析浮點數: '{raw}'";
        return false;
    }

    /// <summary>
    /// 驗證字串值是否符合指定 OdDataType 之格式與值域
    /// </summary>
    public static bool ValidateValueForDataType(string? rawValue, OdDataType dataType, byte sampleNodeId, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(rawValue)) return true; // 未填入預設值由呼叫端決定是否檢查

        string trimmed = rawValue.Trim();

        if (dataType == OdDataType.Boolean)
        {
            if (trimmed.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("false", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (TryEvaluateUInt64(trimmed, sampleNodeId, out ulong bVal, out _) && bVal <= 1)
            {
                return true;
            }

            error = $"BOOLEAN 值 '{rawValue}' 必須為 0、1、true 或 false";
            return false;
        }

        if (CiA301Helper.IsSignedInteger(dataType))
        {
            if (!TryEvaluateInt64(trimmed, sampleNodeId, out long val, out error))
            {
                return false;
            }

            var (min, max) = CiA301Helper.GetSignedBounds(dataType);
            if (val < min || val > max)
            {
                error = $"數值 {val} 超出 {dataType} 合法範圍 [{min}, {max}]";
                return false;
            }
            return true;
        }

        if (CiA301Helper.IsUnsignedInteger(dataType))
        {
            if (!TryEvaluateUInt64(trimmed, sampleNodeId, out ulong val, out error))
            {
                return false;
            }

            var (min, max) = CiA301Helper.GetUnsignedBounds(dataType);
            if (val < min || val > max)
            {
                error = $"數值 {val} (0x{val:X}) 超出 {dataType} 合法範圍 [{min}, {max}]";
                return false;
            }
            return true;
        }

        if (dataType is OdDataType.Real32 or OdDataType.Real64)
        {
            if (!TryEvaluateDouble(trimmed, out double dVal, out error))
            {
                return false;
            }

            if (dataType == OdDataType.Real32 && (dVal < float.MinValue || dVal > float.MaxValue))
            {
                error = $"數值 {dVal} 超出 REAL32 單精度浮點範圍";
                return false;
            }
            return true;
        }

        // 字串、OCTET_STRING、TIME、DOMAIN 與 DEFSTRUCT 允許任意非空表達式
        return true;
    }

    /// <summary>
    /// 比較兩個字串數值大小（依資料型別語意），不可比較型別回傳 false 且不設 error
    /// </summary>
    public static bool TryCompareNumericValues(
        string? leftRaw,
        string? rightRaw,
        OdDataType dataType,
        byte sampleNodeId,
        out int comparison,
        out string? error)
    {
        comparison = 0;
        error = null;
        if (string.IsNullOrWhiteSpace(leftRaw) || string.IsNullOrWhiteSpace(rightRaw))
            return false;

        if (CiA301Helper.IsSignedInteger(dataType))
        {
            if (!TryEvaluateInt64(leftRaw, sampleNodeId, out long l, out error)) return false;
            if (!TryEvaluateInt64(rightRaw, sampleNodeId, out long r, out error)) return false;
            comparison = l.CompareTo(r);
            return true;
        }

        if (CiA301Helper.IsUnsignedInteger(dataType))
        {
            if (!TryEvaluateUInt64(leftRaw, sampleNodeId, out ulong l, out error)) return false;
            if (!TryEvaluateUInt64(rightRaw, sampleNodeId, out ulong r, out error)) return false;
            comparison = l.CompareTo(r);
            return true;
        }

        if (dataType is OdDataType.Real32 or OdDataType.Real64)
        {
            if (!TryEvaluateDouble(leftRaw, out double l, out error)) return false;
            if (!TryEvaluateDouble(rightRaw, out double r, out error)) return false;
            comparison = l.CompareTo(r);
            return true;
        }

        if (dataType == OdDataType.Boolean)
        {
            if (!TryEvaluateBoolAsInt(leftRaw, out int l, out error)) return false;
            if (!TryEvaluateBoolAsInt(rightRaw, out int r, out error)) return false;
            comparison = l.CompareTo(r);
            return true;
        }

        return false;
    }

    private static bool TryEvaluateBoolAsInt(string raw, out int val, out string? error)
    {
        val = 0;
        error = null;
        string t = raw.Trim();
        if (t.Equals("true", StringComparison.OrdinalIgnoreCase)) { val = 1; return true; }
        if (t.Equals("false", StringComparison.OrdinalIgnoreCase)) { val = 0; return true; }
        if (TryParseRawUInt64(t, out ulong u) && u <= 1) { val = (int)u; return true; }
        error = $"無效的 BOOLEAN 值 '{raw}'";
        return false;
    }

    private static bool TryEvaluateNodeIdExpression(string expr, byte sampleNodeId, out ulong value, out string? error)
    {
        value = 0;
        error = null;
        string[] parts = expr.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            error = $"無效的 $NODEID 表達式: '{expr}'";
            return false;
        }

        ulong total = 0;
        bool sawNodeId = false;
        foreach (string part in parts)
        {
            if (part.Equals("$NODEID", StringComparison.OrdinalIgnoreCase))
            {
                sawNodeId = true;
                total += sampleNodeId;
            }
            else if (TryParseRawUInt64(part, out ulong num))
            {
                total += num;
            }
            else
            {
                error = $"無法解析表達式項目 '{part}' 於 '{expr}'";
                return false;
            }
        }

        if (!sawNodeId)
        {
            error = $"表達式格式錯誤: '{expr}'";
            return false;
        }

        value = total;
        return true;
    }

    public static bool TryParseRawUInt64(string text, out ulong value)
    {
        value = 0;
        string s = text.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.TryParse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        if (s.StartsWith("$", StringComparison.Ordinal))
            return ulong.TryParse(s[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        return ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryParseRawInt64(string text, out long value)
    {
        value = 0;
        string s = text.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (ulong.TryParse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong hexVal) && hexVal <= long.MaxValue)
            {
                value = (long)hexVal;
                return true;
            }
            return false;
        }
        if (s.StartsWith("$", StringComparison.Ordinal))
        {
            if (ulong.TryParse(s[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong hexVal) && hexVal <= long.MaxValue)
            {
                value = (long)hexVal;
                return true;
            }
            return false;
        }
        return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
