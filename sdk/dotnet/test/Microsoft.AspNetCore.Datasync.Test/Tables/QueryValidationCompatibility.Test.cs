using Microsoft.AspNetCore.Datasync.InMemory;
using Microsoft.AspNetCore.Datasync.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.AspNetCore.Datasync.Test.Tables;

public class QueryValidationCompatibility_Tests : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection()
        .AddLogging()
        .AddControllers()
        .AddOData(options => options.EnableQueryFeatures())
        .Services.BuildServiceProvider();

    public void Dispose() => _services.Dispose();

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    public async Task NestedAnyQueryHonorsConfiguredDepth(int maximumDepth, bool accepted)
    {
        var repository = new InMemoryRepository<CompatibilityNode>();
        await repository.CreateAsync(new CompatibilityNode
        {
            Children = new List<CompatibilityNode>
            {
                new()
                {
                    Children = new List<CompatibilityNode> { new() { Value = 1 } }
                }
            }
        });
        var controller = CreateController(repository,
            "?$filter=Children/any(parent:parent/Children/any(child:child/Value eq 1))");
        controller.Options.MaxAnyAllExpressionDepth = maximumDepth;

        var result = await controller.QueryAsync();

        if (accepted)
        {
            Assert.False(result is BadRequestObjectResult, (result as BadRequestObjectResult)?.Value?.ToString());
            var page = Assert.IsType<PagedResult>(Assert.IsType<OkObjectResult>(result).Value);
            Assert.Single(page.Items);
        }
        else
        {
            Assert.IsType<BadRequestObjectResult>(result);
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    public async Task NestedExpansionHonorsConfiguredDepth(int maximumDepth, bool accepted)
    {
        var controller = CreateController(new InMemoryRepository<CompatibilityNode>(),
            "?$expand=Children($expand=Children($expand=Children))");
        controller.Options.MaxExpansionDepth = maximumDepth;

        var result = await controller.QueryAsync();

        if (accepted)
        {
            Assert.False(result is BadRequestObjectResult, (result as BadRequestObjectResult)?.Value?.ToString());
            Assert.IsType<OkObjectResult>(result);
        }
        else
        {
            Assert.IsType<BadRequestObjectResult>(result);
        }
    }

    private TableController<CompatibilityNode> CreateController(
        InMemoryRepository<CompatibilityNode> repository, string query)
    {
        var context = new DefaultHttpContext
        {
            RequestServices = _services
        };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost");
        context.Request.Path = "/tables/compatibility";
        context.Request.QueryString = new QueryString(query);
        return new TableController<CompatibilityNode>(repository)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
    }
}

public class CompatibilityNode : InMemoryTableData
{
    public int Value { get; set; }
    public ICollection<CompatibilityNode> Children { get; set; } = new List<CompatibilityNode>();
}
