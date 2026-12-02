using System;
using CotizadorIA.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CotizadorIA.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261202190000_SincronizarCatalogoCultivosExcel")]
    public partial class SincronizarCatalogoCultivosExcel : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "_CultivosExcel" (
                    "Nombre" text NOT NULL PRIMARY KEY
                ) ON COMMIT DROP;

                INSERT INTO "_CultivosExcel" ("Nombre") VALUES
                    ('Aceituna'),
                    ('Agave'),
                    ('Aguacate'),
                    ('Ajo'),
                    ('Ajonjolí'),
                    ('Alfalfa'),
                    ('Algodón hueso'),
                    ('Aloe Vera'),
                    ('Apio'),
                    ('Arándano'),
                    ('Arroz'),
                    ('Avena forrajera en verde'),
                    ('Avena grano'),
                    ('Berenjena'),
                    ('Betabel'),
                    ('Brócoli'),
                    ('Cacahuate'),
                    ('Cacao'),
                    ('Café cereza'),
                    ('Calabacita'),
                    ('Calabaza'),
                    ('Camote'),
                    ('Caña de azúcar'),
                    ('Cebada forrajera en verde'),
                    ('Cebada grano'),
                    ('Cebolla'),
                    ('Chícharo'),
                    ('Chile habanero'),
                    ('Chile Jalapeno'),
                    ('Chile verde'),
                    ('Ciruela'),
                    ('Coco'),
                    ('Col'),
                    ('Coliflor'),
                    ('Crisantemo'),
                    ('Dátil'),
                    ('Durazno'),
                    ('Ejote'),
                    ('Espárrago'),
                    ('Espinaca'),
                    ('Frambuesa'),
                    ('Fresa'),
                    ('Frijol'),
                    ('Garbanzo forrajero'),
                    ('Garbanzo grano'),
                    ('Girasol'),
                    ('Gladiola'),
                    ('Guayaba'),
                    ('Haba'),
                    ('Higo'),
                    ('Hortalizas'),
                    ('Jícama'),
                    ('Lechuga'),
                    ('Lima'),
                    ('Limón'),
                    ('Maguey'),
                    ('Maíz forrajero en verde'),
                    ('Maíz grano'),
                    ('Mandarina'),
                    ('Mango'),
                    ('Manzana'),
                    ('Melón'),
                    ('Naranja'),
                    ('Nochebuena'),
                    ('Nopal'),
                    ('Nuez'),
                    ('Orquídea'),
                    ('Otro'),
                    ('Palma africana o de aceite'),
                    ('Papa'),
                    ('Papaya'),
                    ('Pastos y praderas'),
                    ('Pepino'),
                    ('Pimiento'),
                    ('Piña'),
                    ('Plátano'),
                    ('Rábano'),
                    ('Rosa'),
                    ('Sandía'),
                    ('Semilla de maíz grano'),
                    ('Semilla de trigo grano'),
                    ('Sorgo forrajero en verde'),
                    ('Sorgo grano'),
                    ('Soya'),
                    ('Tabaco'),
                    ('Tomate rojo (jitomate)'),
                    ('Tomate verde'),
                    ('Toronja (pomelo)'),
                    ('Trigo forrajero verde'),
                    ('Trigo grano'),
                    ('Uva'),
                    ('Zanahoria'),
                    ('Zarzamora');

                DELETE FROM "Cultivos" AS cultivo
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "_CultivosExcel" AS valido
                    WHERE UPPER(BTRIM(cultivo."Nombre")) = UPPER(BTRIM(valido."Nombre"))
                );

                DELETE FROM "GruposCultivo" AS grupo
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "Cultivos" AS cultivo
                    WHERE cultivo."GrupoCultivoId" = grupo."Id"
                );
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new InvalidOperationException(
                "La sincronización elimina cultivos fuera del Excel y no se puede revertir.");
        }
    }
}
