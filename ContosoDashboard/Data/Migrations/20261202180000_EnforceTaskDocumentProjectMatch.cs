using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ContosoDashboard.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261202180000_EnforceTaskDocumentProjectMatch")]
public partial class EnforceTaskDocumentProjectMatch : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE TRIGGER [TR_TaskDocumentLinks_ProjectMatch]
            ON [TaskDocumentLinks]
            AFTER INSERT, UPDATE
            AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1
                    FROM inserted AS link
                    INNER JOIN [Tasks] AS task ON task.[TaskId] = link.[TaskId]
                    INNER JOIN [Documents] AS document ON document.[DocumentId] = link.[DocumentId]
                    WHERE task.[ProjectId] IS NULL
                       OR document.[ProjectId] IS NULL
                       OR task.[ProjectId] <> document.[ProjectId]
                )
                BEGIN
                    THROW 51000, 'A task document link requires the same non-null project on both records.', 1;
                END
            END
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER [TR_TaskDocumentLinks_ProjectMatch];");
    }
}
