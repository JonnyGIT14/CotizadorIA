using System;
using CotizadorIA.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CotizadorIA.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261202192000_RenumerarIdsGruposCultivo")]
    public partial class RenumerarIdsGruposCultivo : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "_GrupoCultivoIdMap" ON COMMIT DROP AS
                SELECT
                    "Id" AS "IdAnterior",
                    ROW_NUMBER() OVER (ORDER BY "Nombre")::integer AS "IdNuevo"
                FROM "GruposCultivo";

                ALTER TABLE "Cultivos"
                    DROP CONSTRAINT "FK_Cultivos_GruposCultivo_GrupoCultivoId";

                UPDATE "GruposCultivo" AS grupo
                SET "Id" = -mapa."IdNuevo"
                FROM "_GrupoCultivoIdMap" AS mapa
                WHERE grupo."Id" = mapa."IdAnterior";

                UPDATE "Cultivos" AS cultivo
                SET "GrupoCultivoId" = mapa."IdNuevo"
                FROM "_GrupoCultivoIdMap" AS mapa
                WHERE cultivo."GrupoCultivoId" = mapa."IdAnterior";

                UPDATE "GruposCultivo" AS grupo
                SET "Id" = mapa."IdNuevo"
                FROM "_GrupoCultivoIdMap" AS mapa
                WHERE grupo."Id" = -mapa."IdNuevo";

                ALTER TABLE "Cultivos"
                    ADD CONSTRAINT "FK_Cultivos_GruposCultivo_GrupoCultivoId"
                    FOREIGN KEY ("GrupoCultivoId")
                    REFERENCES "GruposCultivo" ("Id")
                    ON DELETE RESTRICT;

                SELECT setval(
                    pg_get_serial_sequence('"GruposCultivo"', 'Id'),
                    COALESCE(MAX("Id"), 1),
                    COUNT(*) > 0
                )
                FROM "GruposCultivo";
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new InvalidOperationException(
                "La renumeración de grupos no se puede revertir sin los IDs anteriores.");
        }
    }
}
