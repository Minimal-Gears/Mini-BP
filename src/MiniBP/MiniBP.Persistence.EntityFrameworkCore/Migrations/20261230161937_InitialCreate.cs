using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniBP.Persistence.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "minibp");

            migrationBuilder.CreateTable(
                name: "Cases",
                schema: "minibp",
                columns: table => new
                {
                    Id = table.Column<Guid>(nullable: false),
                    WorkflowName = table.Column<string>(nullable: false),
                    CurrentStep = table.Column<string>(nullable: false),
                    Status = table.Column<int>(nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cases", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CaseParameters",
                schema: "minibp",
                columns: table => new
                {
                    Id = table.Column<Guid>(nullable: false),
                    CaseId = table.Column<Guid>(nullable: false),
                    Name = table.Column<string>(nullable: false),
                    ValueJson = table.Column<string>(nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseParameters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CaseParameters_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "minibp",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CaseTracks",
                schema: "minibp",
                columns: table => new
                {
                    Id = table.Column<Guid>(nullable: false),
                    CaseId = table.Column<Guid>(nullable: false),
                    Type = table.Column<int>(nullable: false),
                    Message = table.Column<string>(nullable: false),
                    DataJson = table.Column<string>(nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseTracks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CaseTracks_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "minibp",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Duties",
                schema: "minibp",
                columns: table => new
                {
                    Id = table.Column<Guid>(nullable: false),
                    CaseId = table.Column<Guid>(nullable: false),
                    StepName = table.Column<string>(nullable: false),
                    Title = table.Column<string>(nullable: false),
                    Assignee = table.Column<string>(nullable: true),
                    Priority = table.Column<int>(nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Duties", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Duties_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "minibp",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DutyComments",
                schema: "minibp",
                columns: table => new
                {
                    Id = table.Column<Guid>(nullable: false),
                    DutyId = table.Column<Guid>(nullable: false),
                    AuthorUserId = table.Column<string>(nullable: false),
                    Text = table.Column<string>(nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DutyComments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DutyComments_Duties_DutyId",
                        column: x => x.DutyId,
                        principalSchema: "minibp",
                        principalTable: "Duties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CaseParameters_CaseId",
                schema: "minibp",
                table: "CaseParameters",
                column: "CaseId");

            migrationBuilder.CreateIndex(
                name: "IX_Cases_CreatedAtUtc",
                schema: "minibp",
                table: "Cases",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_CaseTracks_CaseId_CreatedAtUtc",
                schema: "minibp",
                table: "CaseTracks",
                columns: new[] { "CaseId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Duties_CaseId_CompletedAtUtc",
                schema: "minibp",
                table: "Duties",
                columns: new[] { "CaseId", "CompletedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DutyComments_DutyId_CreatedAtUtc",
                schema: "minibp",
                table: "DutyComments",
                columns: new[] { "DutyId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CaseParameters",
                schema: "minibp");

            migrationBuilder.DropTable(
                name: "CaseTracks",
                schema: "minibp");

            migrationBuilder.DropTable(
                name: "DutyComments",
                schema: "minibp");

            migrationBuilder.DropTable(
                name: "Duties",
                schema: "minibp");

            migrationBuilder.DropTable(
                name: "Cases",
                schema: "minibp");
        }
    }
}
