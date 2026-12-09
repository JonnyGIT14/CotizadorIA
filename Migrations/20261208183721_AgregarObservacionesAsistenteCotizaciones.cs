using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CotizadorIA.Migrations
{
    /// <inheritdoc />
    public partial class AgregarObservacionesAsistenteCotizaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Observaciones",
                table: "Cotizaciones",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Observaciones",
                table: "Cotizaciones");
        }
    }
}
