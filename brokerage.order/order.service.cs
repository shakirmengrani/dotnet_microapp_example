using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MongoDB.Driver;
using brokerage.Contract;

namespace brokerage.orders;

public class OrdersService
{
    private readonly IMongoDatabase _db;
    private readonly IMongoCollection<Order> _orders;

    // 👇 Clean Slate: No references to external domain logic or concrete sibling types
    public OrdersService(IMongoDatabase db)
    {
        _db = db;
        _orders = _db.GetCollection<Order>("orders");
    }

    public async Task<List<Order>> GetActiveOrdersAsync() =>
        await _orders.Find(o => o.Status != OrderStatus.Completed && o.Status != OrderStatus.Cancelled).ToListAsync();

    public async Task<Order?> GetOrderByIdAsync(string id) =>
        await _orders.Find(o => o.Id == id).FirstOrDefaultAsync();

    // 1. PLACE ORDER (Pure state transition)
    public async Task<OrderPlacementResult> CreateOrderAsync(Order order)
    {
        order.Status = OrderStatus.Draft;
        order.CreatedAt = DateTime.UtcNow;
        
        await _orders.InsertOneAsync(order);

        if (order.Side == OrderType.Buy)
        {
            // Set to PendingAllocation. An external background worker or orchestrator 
            // will now look for this state and handle communicating with inventory.
            await UpdateStatusInternalAsync(order.Id, OrderStatus.PendingAllocation);
            order.Status = OrderStatus.PendingAllocation;
            return new OrderPlacementResult { Success = true, Order = order };
        }

        // Sell orders default straight to a placeholder allocation state
        order.Status = OrderStatus.Allocated;
        await _orders.ReplaceOneAsync(o => o.Id == order.Id, order);
        return new OrderPlacementResult { Success = true, Order = order };
    }

    // 2. TRIGGER STATE ADVANCEMENT (Decoupled execution request)
    public async Task<TradeExecutionResult> RequestTradeExecutionAsync(string orderId)
    {
        var order = await GetOrderByIdAsync(orderId);
        if (order == null) 
            return new TradeExecutionResult { Success = false, ErrorMessage = "Order not found.", IsNotFound = true };

        // Ensure order has moved past allocation phases before triggering execution
        if (order.Status != OrderStatus.Allocated)
        {
            return new TradeExecutionResult { Success = false, ErrorMessage = "Order cannot be executed unless it has been allocated." };
        }

        // Advancing to Executing state. An external service (like brokerage.accounts) 
        // can now safely process the clearing ledger asynchronously.
        await UpdateStatusInternalAsync(orderId, OrderStatus.Executing);
        return new TradeExecutionResult { Success = true, Message = $"Order status transitioned to Executing. Clearing pending." };
    }

    private async Task UpdateStatusInternalAsync(string orderId, OrderStatus status)
    {
        var update = Builders<Order>.Update
            .Set(o => o.Status, status)
            .Set(o => o.UpdatedAt, DateTime.UtcNow);
        await _orders.UpdateOneAsync(o => o.Id == orderId, update);
    }
}

