using Microsoft.EntityFrameworkCore;
using brokerage.resilientengine.Models;

namespace brokerage.resilientengine.Configuration;

public static class ResilientEngineConfiguration
{
    public static void ConfigureResilientEngineEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TransactionContext>(entity =>
        {
            entity.ToTable("engine_transaction_contexts");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.WorkflowKey)
                  .HasMaxLength(100)
                  .IsRequired();
            entity.Property(t => t.ReferenceId)
                  .HasMaxLength(100)
                  .IsRequired();
            entity.Property(t => t.State)
                  .HasConversion<string>() // Store Enum as string ("Pending", "Completed")
                  .HasMaxLength(50);
            // 🌟 Use PostgreSQL Native JSONB Column Types
            entity.Property(t => t.DataPayload)
                  .HasColumnType("jsonb");
            entity.Property(t => t.HistoryLog)
                  .HasColumnType("jsonb");
            // Indices for fast workflow status lookups
            entity.HasIndex(t => t.WorkflowKey);
            entity.HasIndex(t => t.ReferenceId);
            entity.HasIndex(t => t.State);
        });
    }
}