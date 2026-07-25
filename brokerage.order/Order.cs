using brokerage.Contract;
using brokerage.resilientengine.Engine;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace brokerage.orders;

public class Orders : IAppModule
{
    public override string Name => "Order Execution Loop Engine";
    public override string TechnicalName => "orders";

    public override void ConfigureServices(IServiceCollection services)
    {
        // Registering the local OrdersService. 
        // No sibling cross-references or service dependencies required!
        services.AddScoped<OrdersService>();
        ServiceTypeRegistry.Register("OrdersService", typeof(OrdersService)); // Register the service in the registry
    }

    public override void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/orders").WithTags("Order & Trading Core");

        // 1. GET ACTIVE ORDERS
        group.MapGet("/", async (OrdersService service) =>
        {
            var orders = await service.GetActiveOrdersAsync();
            return Results.Ok(orders);
        });

        // 2. GET ORDER BY ID
        group.MapGet("/{id}", async (string id, OrdersService service) =>
        {
            var order = await service.GetOrderByIdAsync(id);
            return order is not null ? Results.Ok(order) : Results.NotFound();
        });

        // 3. CREATE / PLACE ORDER
        group.MapPost("/", async (Order order, OrdersService service) =>
        {
            var result = await service.CreateOrderAsync(order);

            return result.Success 
                ? Results.Created($"/api/orders/{result.Order!.Id}", result.Order)
                : Results.BadRequest(new { Message = result.ErrorMessage });
        });

        // 4. REQUEST TRADE EXECUTION (Decoupled state change request)
        group.MapPost("/{id}/execute", async (string id, OrdersService service) =>
        {
            var result = await service.RequestTradeExecutionAsync(id);

            if (result.IsNotFound) 
            {
                return Results.NotFound();
            }

            return result.Success
                ? Results.Ok(new { Message = result.Message })
                : Results.BadRequest(new { Message = result.ErrorMessage });
        });
    }
}