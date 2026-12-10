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

/// <summary>필터 단독 동작. 실제 HTTP 응답은 TicketVersionApiTests에서 검증한다.</summary>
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
    public void 버전_충돌은_409_VersionConflict로_바뀐다(Type exceptionType)
    {
        var context = ContextFor((Exception)Activator.CreateInstance(exceptionType)!);

        Filter().OnException(context);

        Assert.True(context.ExceptionHandled);
        var result = Assert.IsType<ConflictObjectResult>(context.Result);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        Assert.Equal("VersionConflict", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public void 다른_예외는_건드리지_않는다()
    {
        var context = ContextFor(new InvalidOperationException());

        Filter().OnException(context);

        Assert.False(context.ExceptionHandled);
        Assert.Null(context.Result);
    }
}
