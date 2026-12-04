using Itsm.Api.Contracts;
using Itsm.Api.Domain;

namespace Itsm.Api.Services;

/// <summary>티켓 상태 전이 검증, SLA 정지 계산, 목록 조회(필터/그룹/정렬/페이징)를 담당.</summary>
public interface ITicketService
{
    Task<TicketListResponse> GetTicketListAsync(TicketListQuery query, CancellationToken ct = default);

    Task<TicketDetailDto?> GetTicketDetailAsync(int ticketId, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> CreateTicketAsync(CreateTicketRequest request, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> UpdateTicketAsync(int ticketId, UpdateTicketRequest request, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> UpdateStatusAsync(int ticketId, UpdateTicketStatusRequest request, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> AddAssigneeAsync(int ticketId, AddAssigneeRequest request, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> RemoveAssigneeAsync(int ticketId, int userId, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> AddObserverAsync(int ticketId, AddObserverRequest request, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> RemoveObserverAsync(int ticketId, int userId, CancellationToken ct = default);

    Task<List<CommentDto>> GetCommentsAsync(int ticketId, CancellationToken ct = default);

    Task<ServiceResult<CommentDto>> AddCommentAsync(int ticketId, CreateCommentRequest request, CancellationToken ct = default);

    /// <summary>
    /// 티켓의 SLA 정지 누적 시간을 TicketStatusEvent(IsSlaPauseEvent=true) 로그로부터 매번 계산한다.
    /// 컬럼 캐싱을 쓰지 않는 이유는 CLAUDE.md "핑퐁/SLA 정지 로직 설계 의도" 참고.
    /// </summary>
    /// <param name="asOf">정지 중인 상태로 아직 재개 이벤트가 없을 때 "지금"으로 볼 시각. 기본 UtcNow.</param>
    Task<TimeSpan> CalculatePausedDurationAsync(int ticketId, DateTime? asOf = null, CancellationToken ct = default);
}

/// <summary>단순 성공/실패(+에러 메시지) 래퍼. 컨트롤러가 400/404 구분에 사용.</summary>
public class ServiceResult<T>
{
    public bool Succeeded { get; private init; }
    public T? Value { get; private init; }
    public string? Error { get; private init; }
    public ServiceErrorType ErrorType { get; private init; }

    public static ServiceResult<T> Success(T value) => new() { Succeeded = true, Value = value };

    public static ServiceResult<T> Fail(string error, ServiceErrorType type = ServiceErrorType.BadRequest) =>
        new() { Succeeded = false, Error = error, ErrorType = type };
}

public enum ServiceErrorType
{
    BadRequest,
    NotFound,
    Conflict
}
