using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Persistence.Migrations;

[DbContext(typeof(EnrollmentDbContext))]
[Migration("20261219180000_AddEnrollmentOutbox")]
internal sealed class AddEnrollmentOutbox : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EnrollmentOutboxMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(
                    type: "uniqueidentifier",
                    nullable: false),
                EventType = table.Column<string>(
                    type: "nvarchar(100)",
                    maxLength: 100,
                    nullable: false),
                PartitionKey = table.Column<Guid>(
                    type: "uniqueidentifier",
                    nullable: false),
                Payload = table.Column<string>(
                    type: "nvarchar(max)",
                    nullable: false),
                OccurredOnUtc = table.Column<DateTimeOffset>(
                    type: "datetimeoffset",
                    nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(
                    type: "datetimeoffset",
                    nullable: false),
                PublishedAtUtc = table.Column<DateTimeOffset>(
                    type: "datetimeoffset",
                    nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey(
                    "PK_EnrollmentOutboxMessages",
                    message => message.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EnrollmentOutboxMessages_PublishedAtUtc_CreatedAtUtc",
            table: "EnrollmentOutboxMessages",
            columns: new[] { "PublishedAtUtc", "CreatedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "EnrollmentOutboxMessages");
    }
}
