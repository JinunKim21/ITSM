namespace Itsm.Api.Shared;

/// <summary>단순 성공/실패(+에러 메시지) 래퍼. 컨트롤러가 400/404/409 구분에 사용.</summary>
public class ServiceResult<T>
{
    public bool Succeeded { get; private init; }
    public T? Value { get; private init; }
    public string? Error { get; private init; }
    public ServiceErrorType ErrorType { get; private init; }

    /// <summary>티켓을 바꾼 요청이면 알림에 쓸 변경 내용(응답 본문에는 나가지 않음). 바뀐 게 없으면 null.</summary>
    public TicketChanges? Changes { get; private init; }

    public static ServiceResult<T> Success(T value, TicketChanges? changes = null) =>
        new() { Succeeded = true, Value = value, Changes = changes };

    public static ServiceResult<T> Fail(string error, ServiceErrorType type = ServiceErrorType.BadRequest) =>
        new() { Succeeded = false, Error = error, ErrorType = type };
}

public enum ServiceErrorType
{
    BadRequest,
    NotFound,
    Conflict,
    Forbidden,
    /// <summary>바깥 서비스(Graph 등)를 지금 쓸 수 없다 — 503.</summary>
    Unavailable
}
