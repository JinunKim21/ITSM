using System.Text.Json;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Itsm.Api.Tests.Concurrency;

/// <summary>필터 단독 동작. 최신 상세(current)까지 포함한 실제 응답은 TicketVersionApiTests에서 HTTP로 검증한다.</summary>
public class ConcurrencyConflictFilterTests
{
    private static ExceptionContext ContextFor(Exception ex) =>
        new(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>())
        {
            Exception = ex
        };

    private static ConcurrencyConflictFilter Filter() => new(NullLogger<ConcurrencyConflictFilter>.Instance);

    [Theory]
    [InlineData(typeof(DbUpdateConcurrencyException))]
    [InlineData(typeof(VersionConflictException))]
    public async Task 버전_충돌은_409_VersionConflict로_바뀐다(Type exceptionType)
    {
        var context = ContextFor((Exception)Activator.CreateInstance(exceptionType)!);

        await Filter().OnExceptionAsync(context);

        Assert.True(context.ExceptionHandled);
        var result = Assert.IsType<ConflictObjectResult>(context.Result);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        Assert.Equal("VersionConflict", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task 다른_예외는_건드리지_않는다()
    {
        var context = ContextFor(new InvalidOperationException());

        await Filter().OnExceptionAsync(context);

        Assert.False(context.ExceptionHandled);
        Assert.Null(context.Result);
    }
}
