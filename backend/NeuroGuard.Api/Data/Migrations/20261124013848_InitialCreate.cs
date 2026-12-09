using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NeuroGuard.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Recordings",
                columns: table => new
                {
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Dataset = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Channel = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SourceSamplingRateHz = table.Column<int>(type: "integer", nullable: false),
                    EpochCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Recordings", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "Sessions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RecordingCode = table.Column<string>(type: "character varying(32)", nullable: false),
                    SpeedFactor = table.Column<double>(type: "double precision", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    TotalEpochs = table.Column<int>(type: "integer", nullable: false),
                    ProcessedEpochs = table.Column<int>(type: "integer", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FinishedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ModelDescription = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Error = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sessions_Recordings_RecordingCode",
                        column: x => x.RecordingCode,
                        principalTable: "Recordings",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EpochResults",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SessionId = table.Column<int>(type: "integer", nullable: false),
                    EpochIndex = table.Column<int>(type: "integer", nullable: false),
                    TrueStage = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    PredictedStage = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Confidence = table.Column<double>(type: "double precision", nullable: false),
                    DeltaPower = table.Column<double>(type: "double precision", nullable: false),
                    ThetaPower = table.Column<double>(type: "double precision", nullable: false),
                    AlphaPower = table.Column<double>(type: "double precision", nullable: false),
                    SigmaPower = table.Column<double>(type: "double precision", nullable: false),
                    BetaPower = table.Column<double>(type: "double precision", nullable: false),
                    TotalPower = table.Column<double>(type: "double precision", nullable: false),
                    ProbabilityWake = table.Column<double>(type: "double precision", nullable: false),
                    ProbabilityN1 = table.Column<double>(type: "double precision", nullable: false),
                    ProbabilityN2 = table.Column<double>(type: "double precision", nullable: false),
                    ProbabilityN3 = table.Column<double>(type: "double precision", nullable: false),
                    ProbabilityRem = table.Column<double>(type: "double precision", nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EpochResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EpochResults_Sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EpochResults_SessionId_EpochIndex",
                table: "EpochResults",
                columns: new[] { "SessionId", "EpochIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_RecordingCode",
                table: "Sessions",
                column: "RecordingCode");

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_StartedAtUtc",
                table: "Sessions",
                column: "StartedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EpochResults");

            migrationBuilder.DropTable(
                name: "Sessions");

            migrationBuilder.DropTable(
                name: "Recordings");
        }
    }
}
