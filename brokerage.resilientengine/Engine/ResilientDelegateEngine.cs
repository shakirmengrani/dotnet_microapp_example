using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using brokerage.resilientengine.Models;
using MongoDB.Driver;

namespace brokerage.resilientengine.Engine;

public class ResilientDelegateEngine
{
    private readonly IMongoCollection<TransactionContext> _stateCollection;
    
    // 🌟 CHANGED: Group pipelines by a distinct workflow key identifier
    private readonly ConcurrentDictionary<string, List<(string StepName, Func<TransactionContext, Task<bool>> Execute, Func<TransactionContext, Task> Compensate)>> _workflows = new();

    public ResilientDelegateEngine(IMongoDatabase database)
    {
        _stateCollection = database.GetCollection<TransactionContext>("sys_delegate_states");
    }

    // 🌟 CHANGED: Accept a workflowKey parameter during booting wire-up
    public void RegisterStep(string workflowKey, string stepName, Func<TransactionContext, Task<bool>> execute, Func<TransactionContext, Task> compensate)
    {
        var pipeline = _workflows.GetOrAdd(workflowKey, _ => new());
        pipeline.Add((stepName, execute, compensate));
    }

    public async Task<bool> RunAsync(string workflowKey, TransactionContext ctx)
    {
        if (!_workflows.TryGetValue(workflowKey, out var pipeline))
        {
            throw new ArgumentException($"Workflow type '{workflowKey}' was not registered by any loaded addon modules.");
        }

        ctx.State = DelegateState.Running;
        await _stateCollection.InsertOneAsync(ctx);

        while (ctx.CurrentStep < pipeline.Count)
        {
            var (stepName, execute, _) = pipeline[ctx.CurrentStep];
            await UpdateCheckpointAsync(ctx, $"[{workflowKey}] Running step: {stepName}");

            try
            {
                bool success = await execute(ctx);
                if (success)
                {
                    ctx.CurrentStep++;
                }
                else
                {
                    return await TriggerInvertCompensationsAsync(pipeline, ctx, $"Step failed: {stepName}");
                }
            }
            catch (Exception ex)
            {
                return await TriggerInvertCompensationsAsync(pipeline, ctx, $"Step crashed: {ex.Message}");
            }
        }

        ctx.State = DelegateState.Completed;
        await _stateCollection.ReplaceOneAsync(w => w.Id == ctx.Id, ctx);
        return true;
    }

    private async Task<bool> TriggerInvertCompensationsAsync(
        List<(string StepName, Func<TransactionContext, Task<bool>> Execute, Func<TransactionContext, Task> Compensate)> pipeline, 
        TransactionContext ctx, 
        string failureReason)
    {
        ctx.State = DelegateState.Compensating;
        ctx.HistoryLog.Add($"❌ Failure: {failureReason}. Initiating rollback sequence.");
        ctx.CurrentStep--; 

        while (ctx.CurrentStep >= 0)
        {
            var (stepName, _, compensate) = pipeline[ctx.CurrentStep];
            await UpdateCheckpointAsync(ctx, $"Compensating step: {stepName}");

            try
            {
                await compensate(ctx);
                ctx.HistoryLog.Add($"↩️ Rollback clean: {stepName}");
            }
            catch (Exception ex)
            {
                ctx.HistoryLog.Add($"⚠️ Rollback fault on {stepName}: {ex.Message}");
            }

            ctx.CurrentStep--;
        }

        ctx.State = DelegateState.Failed;
        await _stateCollection.ReplaceOneAsync(w => w.Id == ctx.Id, ctx);
        return false;
    }

    private async Task UpdateCheckpointAsync(TransactionContext ctx, string logEntry)
    {
        ctx.HistoryLog.Add($"[{DateTime.UtcNow:HH:mm:ss}] {logEntry}");
        await _stateCollection.ReplaceOneAsync(w => w.Id == ctx.Id, ctx);
    }
}