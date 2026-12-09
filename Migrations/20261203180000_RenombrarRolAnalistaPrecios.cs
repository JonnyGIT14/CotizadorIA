using CotizadorIA.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CotizadorIA.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261203180000_RenombrarRolAnalistaPrecios")]
public partial class RenombrarRolAnalistaPrecios : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM "Rol" WHERE "Nombre" = 'Analista de Precios')
                    AND EXISTS (SELECT 1 FROM "Rol" WHERE "Nombre" = 'Customer Services') THEN
                    RAISE EXCEPTION 'No se puede renombrar el rol: ya existe Customer Services.';
                END IF;

                UPDATE "Rol"
                SET "Nombre" = 'Customer Services',
                    "FechaModificacion" = CURRENT_TIMESTAMP
                WHERE "Nombre" = 'Analista de Precios';
            END $$;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM "Rol" WHERE "Nombre" = 'Analista de Precios')
                    AND EXISTS (SELECT 1 FROM "Rol" WHERE "Nombre" = 'Customer Services') THEN
                    RAISE EXCEPTION 'No se puede revertir el nombre del rol: ya existe Analista de Precios.';
                END IF;

                UPDATE "Rol"
                SET "Nombre" = 'Analista de Precios',
                    "FechaModificacion" = CURRENT_TIMESTAMP
                WHERE "Nombre" = 'Customer Services';
            END $$;
            """);
    }
}
