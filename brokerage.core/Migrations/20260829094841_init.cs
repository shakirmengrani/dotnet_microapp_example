using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace brokerage.core.Migrations
{
    /// <inheritdoc />
    public partial class init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "engine_transaction_contexts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkflowKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ReferenceId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CurrentStep = table.Column<int>(type: "integer", nullable: false),
                    State = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DataPayload = table.Column<string>(type: "jsonb", nullable: false),
                    HistoryLog = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_engine_transaction_contexts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_engine_transaction_contexts_ReferenceId",
                table: "engine_transaction_contexts",
                column: "ReferenceId");

            migrationBuilder.CreateIndex(
                name: "IX_engine_transaction_contexts_State",
                table: "engine_transaction_contexts",
                column: "State");

            migrationBuilder.CreateIndex(
                name: "IX_engine_transaction_contexts_WorkflowKey",
                table: "engine_transaction_contexts",
                column: "WorkflowKey");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "engine_transaction_contexts");
        }
    }
}
