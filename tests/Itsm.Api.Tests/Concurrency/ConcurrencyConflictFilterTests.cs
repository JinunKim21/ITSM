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

public class ConcurrencyConflictFilterTests
{
    private static ExceptionContext ContextFor(Exception ex) =>
        new(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>())
        {
            Exception = ex
        };

    [Fact]
    public void 동시성_예외는_409_VersionConflict로_바뀐다()
    {
        var context = ContextFor(new DbUpdateConcurrencyException());

        new ConcurrencyConflictFilter(NullLogger<ConcurrencyConflictFilter>.Instance).OnException(context);

        Assert.True(context.ExceptionHandled);
        var result = Assert.IsType<ConflictObjectResult>(context.Result);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        Assert.Equal("VersionConflict", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public void 다른_예외는_건드리지_않는다()
    {
        var context = ContextFor(new InvalidOperationException());

        new ConcurrencyConflictFilter(NullLogger<ConcurrencyConflictFilter>.Instance).OnException(context);

        Assert.False(context.ExceptionHandled);
        Assert.Null(context.Result);
    }
}
