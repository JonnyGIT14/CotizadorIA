using CotizadorIA.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CotizadorIA.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261203183000_CorregirDescripcionCustomerServices")]
public partial class CorregirDescripcionCustomerServices : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE "Rol"
            SET "Descripcion" = 'Gestion de costos y precios',
                "FechaModificacion" = CURRENT_TIMESTAMP
            WHERE "Nombre" = 'Customer Services'
                AND "Descripcion" = 'Gestión de clientes y soporte comercial';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
