using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Biblioteca.Migrations;

[DbContext(typeof(LibraryContext))]
[Migration("20261204000000_Ratings")]
public partial class Ratings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Rating",
            columns: table => new
            {
                ID = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ReaderId = table.Column<int>(type: "int", nullable: false),
                BookID = table.Column<int>(type: "int", nullable: false),
                Stars = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Rating", x => x.ID);
                table.CheckConstraint("CK_Rating_Stars", "Stars BETWEEN 1 AND 5");
                table.ForeignKey("FK_Rating_Book_BookID", x => x.BookID, "Book", "ID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex("IX_Rating_BookID", "Rating", "BookID");
        migrationBuilder.CreateIndex("IX_Rating_ReaderId_BookID", "Rating",
            new[] { "ReaderId", "BookID" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("Rating");
    }
}
