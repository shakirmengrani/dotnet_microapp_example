using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using MongoDB.Bson;
using MongoDB.Driver;
using brokerage.resilientengine.Engine;
using brokerage.resilientengine.Models;

namespace brokerage.sourcing;

public class SourcingService
{
    private readonly IMongoCollection<RfqDeal> _rfqs;
    private readonly IMongoCollection<RfqMessage> _messages;
    private readonly ResilientDelegateEngine _resilientEngine;

    public SourcingService(IMongoDatabase database, ResilientDelegateEngine resilientEngine)
    {
        _rfqs = database.GetCollection<RfqDeal>("sourcing_rfqs");
        _messages = database.GetCollection<RfqMessage>("sourcing_rfq_messages");
        _resilientEngine = resilientEngine;
    }

    // 1. GET ALL RFQs
    public async Task<List<RfqDeal>> GetAllRfqsAsync() =>
        await _rfqs.Find(_ => true).ToListAsync();

    // 2. GET RFQ BY ID WITH MESSAGES
    public async Task<IResult> GetRfqThreadAsync(string rfqId)
    {
        var rfq = await _rfqs.Find(r => r.Id == rfqId).FirstOrDefaultAsync();
        if (rfq == null) return Results.NotFound("RFQ deal not found.");

        var messages = await _messages
            .Find(m => m.RfqId == rfqId)
            .SortBy(m => m.Timestamp)
            .ToListAsync();

        return Results.Ok(new { Rfq = rfq, Messages = messages });
    }

    // 3. CREATE NEW RFQ
    public async Task<IResult> CreateRfqAsync(CreateRfqRequest req)
    {
        var rfq = new RfqDeal
        {
            BuyerContactId = req.BuyerContactId,
            // SellerContactId = req.SellerContactId,
            Sku = req.Sku,
            TargetQuantity = req.TargetQuantity,
            TargetUnitPrice = req.TargetUnitPrice,
            Status = RfqStatus.Open
        };

        await _rfqs.InsertOneAsync(rfq);
        return Results.Created($"/api/sourcing/rfqs/{rfq.Id}", rfq);
    }

    // 4. POST NEGOTIATION MESSAGE
    public async Task<IResult> PostMessageAsync(string rfqId, SendRfqMessageRequest req)
    {
        var rfq = await _rfqs.Find(r => r.Id == rfqId).FirstOrDefaultAsync();
        if (rfq == null) return Results.NotFound("RFQ deal not found.");

        if (rfq.Status == RfqStatus.Accepted || rfq.Status == RfqStatus.Cancelled)
            return Results.BadRequest($"Cannot send messages: RFQ is already {rfq.Status}.");

        var message = new RfqMessage
        {
            RfqId = rfqId,
            SenderContactId = req.SenderContactId,
            SenderRole = req.SenderRole,
            Text = req.Text,
            CounterUnitPrice = req.CounterUnitPrice,
            CounterQuantity = req.CounterQuantity
        };

        await _messages.InsertOneAsync(message);

        // Update RFQ status to Negotiating if counter terms were provided
        if (req.CounterUnitPrice.HasValue || req.CounterQuantity.HasValue)
        {
            await _rfqs.UpdateOneAsync(
                r => r.Id == rfqId,
                Builders<RfqDeal>.Update.Set(r => r.Status, RfqStatus.Negotiating)
            );
        }

        return Results.Created($"/api/sourcing/rfqs/{rfqId}/messages/{message.Id}", message);
    }

    // 5. 🚀 ACCEPT RFQ & RUN RESILIENT SAGA WORKFLOW
    public async Task<IResult> AcceptRfqAndFulfillAsync(string rfqId, AcceptRfqRequest req)
    {
        var rfq = await _rfqs.Find(r => r.Id == rfqId).FirstOrDefaultAsync();
        if (rfq == null) return Results.NotFound("RFQ deal not found.");

        if (rfq.Status == RfqStatus.Accepted)
            return Results.BadRequest("RFQ deal is already accepted and finalized.");

        // Create transaction context using Bson ObjectId string
        var context = new TransactionContext
        {
            Id = ObjectId.GenerateNewId().ToString(),
            WorkflowKey = "RFQ_ACCEPTANCE_WORKFLOW",
            ReferenceId = rfqId,
            State = DelegateState.Pending
        };

        // Attach payload for step delegates
        context.SetPayload(new RfqAcceptancePayload
        {
            RfqId = rfq.Id,
            SellerContactId = req.AcceptedByContactId,
            BuyerContactId = rfq.BuyerContactId,
            Sku = rfq.Sku,
            Quantity = req.FinalQuantity,
            UnitPrice = req.FinalUnitPrice
        });

        // Trigger ResilientDelegateEngine saga loop
        bool isCompleted = await _resilientEngine.RunAsync("RFQ_ACCEPTANCE_WORKFLOW", context);

        if (!isCompleted)
        {
            return Results.BadRequest(new
            {
                Message = "RFQ transaction failed during execution. Inverted compensations executed.",
                TransactionId = context.Id,
                Logs = context.HistoryLog
            });
        }

        return Results.Ok(new
        {
            Message = "RFQ deal accepted and trade settled cleanly across modules.",
            TransactionId = context.Id,
            Logs = context.HistoryLog
        });
    }

    // Helper methods used for saga step delegates
    public async Task<bool> MarkRfqAsAcceptedAsync(string rfqId, string sellerId, int quantity, decimal unitPrice)
    {
        var result = await _rfqs.UpdateOneAsync(
            r => r.Id == rfqId && r.Status != RfqStatus.Accepted,
            Builders<RfqDeal>.Update
                .Set(r => r.Status, RfqStatus.Accepted)
                .Set(r => r.SellerContactId, sellerId)
                .Set(r => r.FinalQuantity, quantity)
                .Set(r => r.FinalUnitPrice, unitPrice)
                .Set(r => r.ClosedAt, DateTime.UtcNow)
        );
        return result.ModifiedCount > 0;
    }

    public async Task RevertRfqStatusAsync(string rfqId)
    {
        await _rfqs.UpdateOneAsync(
            r => r.Id == rfqId,
            Builders<RfqDeal>.Update
                .Set(r => r.Status, RfqStatus.Negotiating)
                .Unset(r => r.ClosedAt)
        );
    }
}