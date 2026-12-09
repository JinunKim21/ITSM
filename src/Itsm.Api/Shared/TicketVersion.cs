using Itsm.Api.Domain;

namespace Itsm.Api.Shared;

/// <summary>
/// 티켓 버전(= Ticket.RowVersion을 base64로 바꾼 문자열) 변환과 If-Match 비교.
/// 클라이언트는 이 문자열을 해석하지 않고, 받은 값을 수정 요청의 If-Match 헤더로 그대로 돌려보낸다.
/// </summary>
public static class TicketVersion
{
    /// <summary>rowversion 8바이트 → base64 문자열(DTO의 Version, ETag 값).</summary>
    public static string Format(byte[] rowVersion) => Convert.ToBase64String(rowVersion);

    /// <summary>ETag/If-Match 헤더 형식(따옴표 포함).</summary>
    public static string ToETag(string version) => $"\"{version}\"";

    /// <summary>
    /// If-Match 헤더를 해석한다. 헤더가 없거나 "*"이면 expected=null(검사 안 함)로 성공.
    /// 형식이 잘못됐거나(base64 아님, 8바이트 아님) 값이 여러 개면 false → 400.
    /// </summary>
    public static bool TryParseIfMatch(string? header, out byte[]? expected)
    {
        expected = null;
        if (string.IsNullOrWhiteSpace(header)) return true;

        var value = header.Trim();
        if (value == "*") return true;
        if (value.Contains(',')) return false; // 티켓 하나에 버전은 하나

        // rowversion은 강한 검증자라 약한 표시(W/)는 의미가 없지만, 붙어 와도 값은 그대로 비교한다.
        if (value.StartsWith("W/", StringComparison.Ordinal)) value = value[2..];
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"') value = value[1..^1];

        try
        {
            expected = Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            return false;
        }

        if (expected.Length == 8) return true;
        expected = null;
        return false;
    }

    /// <summary>
    /// 클라이언트가 본 버전(expected)과 방금 읽은 티켓의 버전이 다르면 VersionConflictException.
    /// expected가 null이면(If-Match 없음) 검사하지 않는다.
    /// 티켓을 읽은 직후, 업무 규칙 검사보다 먼저 호출할 것 — 오래된 화면에서 보낸 요청이
    /// "전이 불가"(400) 같은 엉뚱한 이유로 실패하지 않고 409로 안내되도록.
    /// 같으면 EF가 저장 시 이 값을 WHERE 절에 쓰므로, 읽은 뒤 저장 전에 끼어든 변경도 1단계와 같은 경로로 잡힌다.
    /// </summary>
    public static void EnsureMatches(Ticket ticket, byte[]? expected)
    {
        if (expected == null) return;
        if (!ticket.RowVersion.AsSpan().SequenceEqual(expected))
            throw new VersionConflictException();
    }
}

/// <summary>If-Match로 받은 버전이 현재 티켓 버전과 다를 때. ConcurrencyConflictFilter가 409로 바꾼다.</summary>
public sealed class VersionConflictException : Exception
{
    public VersionConflictException() : base("요청한 버전이 현재 티켓 버전과 다릅니다.") { }
}
