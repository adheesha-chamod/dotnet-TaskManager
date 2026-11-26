using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskManagerApi.Migrations
{
    /// <inheritdoc />
    public partial class SeedSampleTasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Sample data only. Ids are fixed so that Down can remove exactly these rows.
            var created = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);

            migrationBuilder.InsertData(
                table: "task_items",
                columns: ["id", "title", "description", "status", "due_date", "created_at", "updated_at"],
                values: new object[,]
                {
                    { 1, "Set up the project", "Create the solution and the API project", "Done", null, created, created },
                    { 2, "Build the task API", "CRUD endpoints with validation and error handling", "InProgress", new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), created, created },
                    { 3, "Write the documentation", null, "Todo", new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero), created, created }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(table: "task_items", keyColumn: "id", keyValues: new object[] { 1, 2, 3 });
        }
    }
}
