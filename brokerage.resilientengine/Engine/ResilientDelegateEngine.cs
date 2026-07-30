using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using brokerage.resilientengine.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace brokerage.resilientengine.Engine;

public class ResilientDelegateEngine
{
    private readonly IServiceScopeFactory _scopeFactory;
    
    // Pipelines are thread-safe and registered at startup
    private readonly ConcurrentDictionary<string, List<(string StepName, Func<TransactionContext, Task<bool>> Execute, Func<TransactionContext, Task> Compensate)>> _workflows = new();

    // 🌟 Inject IServiceScopeFactory to safely create isolated DbContext scopes per execution
    public ResilientDelegateEngine(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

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

        ctx.WorkflowKey = workflowKey;
        ctx.State = DelegateState.Executing;
        ctx.CreatedAt = DateTime.UtcNow;

        // Persist initial state
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DbContext>();
            db.Set<TransactionContext>().Add(ctx);
            await db.SaveChangesAsync();
        }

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
        await UpdateCheckpointAsync(ctx, "Workflow completed successfully.");
        return true;
    }

    private async Task<bool> TriggerInvertCompensationsAsync(
        List<(string StepName, Func<TransactionContext, Task<bool>> Execute, Func<TransactionContext, Task> Compensate)> pipeline, 
        TransactionContext ctx, 
        string failureReason)
    {
        // 🌟 Fix state transition tracking during rollbacks
        ctx.State = DelegateState.Executing; // Remains in processing/executing mode until finished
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
        await UpdateCheckpointAsync(ctx, "Workflow failed after rollback attempt.");
        return false;
    }

    private async Task UpdateCheckpointAsync(TransactionContext ctx, string logEntry)
    {
        ctx.HistoryLog.Add($"[{DateTime.UtcNow:HH:mm:ss}] {logEntry}");
        ctx.UpdatedAt = DateTime.UtcNow;

        // 🌟 Save checkpoint using an isolated DbContext scope to avoid thread conflicts
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DbContext>();
        
        db.Set<TransactionContext>().Update(ctx);
        await db.SaveChangesAsync();
    }
}