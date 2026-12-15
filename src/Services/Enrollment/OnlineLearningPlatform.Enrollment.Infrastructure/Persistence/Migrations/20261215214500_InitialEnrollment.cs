using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Persistence.Migrations;

[DbContext(typeof(EnrollmentDbContext))]
[Migration("20261215214500_InitialEnrollment")]
internal sealed class InitialEnrollment : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Enrollments",
            columns: table => new
            {
                Id = table.Column<Guid>(
                    type: "uniqueidentifier",
                    nullable: false),
                StudentId = table.Column<Guid>(
                    type: "uniqueidentifier",
                    nullable: false),
                CourseId = table.Column<Guid>(
                    type: "uniqueidentifier",
                    nullable: false),
                IsActive = table.Column<bool>(
                    type: "bit",
                    nullable: false),
                CancellationReason = table.Column<string>(
                    type: "nvarchar(250)",
                    maxLength: 250,
                    nullable: true),
                Source = table.Column<string>(
                    type: "nvarchar(20)",
                    maxLength: 20,
                    nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Enrollments", enrollment => enrollment.Id);
            });

        migrationBuilder.CreateTable(
            name: "IdempotentRequests",
            columns: table => new
            {
                Operation = table.Column<string>(
                    type: "varchar(160)",
                    maxLength: 160,
                    nullable: false),
                IdempotencyKey = table.Column<Guid>(
                    type: "uniqueidentifier",
                    nullable: false),
                RequestPayloadHash = table.Column<string>(
                    type: "char(64)",
                    fixedLength: true,
                    maxLength: 64,
                    nullable: false),
                State = table.Column<string>(
                    type: "varchar(16)",
                    maxLength: 16,
                    nullable: false),
                ProcessingToken = table.Column<Guid>(
                    type: "uniqueidentifier",
                    nullable: true),
                LeaseExpiresAtUtc = table.Column<DateTimeOffset>(
                    type: "datetimeoffset",
                    nullable: true),
                ResponseStatusCode = table.Column<int>(
                    type: "int",
                    nullable: true),
                ResponseBody = table.Column<string>(
                    type: "nvarchar(max)",
                    nullable: true),
                ResponseHeaders = table.Column<string>(
                    type: "nvarchar(max)",
                    nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(
                    type: "datetimeoffset",
                    nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(
                    type: "datetimeoffset",
                    nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(
                    type: "datetimeoffset",
                    nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey(
                    "PK_IdempotentRequests",
                    request => new { request.Operation, request.IdempotencyKey });
            });

        migrationBuilder.CreateIndex(
            name: "IX_IdempotentRequests_ExpiresAtUtc",
            table: "IdempotentRequests",
            column: "ExpiresAtUtc");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Enrollments");
        migrationBuilder.DropTable(name: "IdempotentRequests");
    }
}
