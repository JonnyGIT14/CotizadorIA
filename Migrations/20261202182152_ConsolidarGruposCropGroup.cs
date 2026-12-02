using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CotizadorIA.Migrations
{
    /// <inheritdoc />
    public partial class ConsolidarGruposCropGroup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "_CropGroupMap" (
                    "Cultivo" text NOT NULL,
                    "Grupo" text NOT NULL
                ) ON COMMIT DROP;

                INSERT INTO "_CropGroupMap" ("Cultivo", "Grupo") VALUES
                    ('Aceituna', 'OTHERS'),
                    ('Agave', 'OTHERS'),
                    ('Aguacate', 'RM AVOCADO'),
                    ('Ajo', 'VEGETABLES'),
                    ('Ajonjolí', 'OTHERS'),
                    ('Alfalfa', 'RM ALFALFA'),
                    ('Algodón hueso', 'RM COTTON'),
                    ('Aloe Vera', 'OTHERS'),
                    ('Apio', 'VEGETABLES'),
                    ('Arándano', 'COMMODITY CROPS'),
                    ('Arroz', 'EXTENSIVE CROPS'),
                    ('Avena forrajera en verde', 'EXTENSIVE CROPS'),
                    ('Avena grano', 'RM GRAINS'),
                    ('Berenjena', 'VEGETABLES'),
                    ('Betabel', 'VEGETABLES'),
                    ('Brócoli', 'VEGETABLES'),
                    ('Cacahuate', 'OTHERS'),
                    ('Cacao', 'OTHERS'),
                    ('Café cereza', 'OTHERS'),
                    ('Calabacita', 'VEGETABLES'),
                    ('Calabaza', 'VEGETABLES'),
                    ('Camote', 'OTHERS'),
                    ('Caña de azúcar', 'RM SUGARCANE'),
                    ('Cebada forrajera en verde', 'EXTENSIVE CROPS'),
                    ('Cebada grano', 'RM GRAINS'),
                    ('Cebolla', 'VEGETABLES'),
                    ('Chícharo', 'OTHERS'),
                    ('Chile habanero', 'VEGETABLES'),
                    ('Chile Jalapeno', 'VEGETABLES'),
                    ('Chile verde', 'VEGETABLES'),
                    ('Ciruela', 'OTHERS'),
                    ('Coco', 'OTHERS'),
                    ('Col', 'VEGETABLES'),
                    ('Coliflor', 'VEGETABLES'),
                    ('Crisantemo', 'FLOWERS'),
                    ('Dátil', 'OTHERS'),
                    ('Durazno', 'OTHERS'),
                    ('Ejote', 'OTHERS'),
                    ('Espárrago', 'VEGETABLES'),
                    ('Espinaca', 'VEGETABLES'),
                    ('Frambuesa', 'COMMODITY CROPS'),
                    ('Fresa', 'COMMODITY CROPS'),
                    ('Frijol', 'OTHERS'),
                    ('Garbanzo forrajero', 'EXTENSIVE CROPS'),
                    ('Garbanzo grano', 'RM GRAINS'),
                    ('Girasol', 'FLOWERS'),
                    ('Gladiola', 'FLOWERS'),
                    ('Guayaba', 'OTHERS'),
                    ('Haba', 'OTHERS'),
                    ('Higo', 'OTHERS'),
                    ('Hortalizas', 'VEGETABLES'),
                    ('Jícama', 'OTHERS'),
                    ('Lechuga', 'VEGETABLES'),
                    ('Lima', 'OTHERS'),
                    ('Limón', 'STRATEGIC CROPS'),
                    ('Maguey', 'OTHERS'),
                    ('Maíz forrajero en verde', 'EXTENSIVE CROPS'),
                    ('Maíz grano', 'RM GRAINS'),
                    ('Mandarina', 'STRATEGIC CROPS'),
                    ('Mango', 'STRATEGIC CROPS'),
                    ('Manzana', 'STRATEGIC CROPS'),
                    ('Melón', 'STRATEGIC CROPS'),
                    ('Naranja', 'STRATEGIC CROPS'),
                    ('Nochebuena', 'FLOWERS'),
                    ('Nopal', 'OTHERS'),
                    ('Nuez', 'STRATEGIC CROPS'),
                    ('Orquídea', 'FLOWERS'),
                    ('Otro', 'OTHERS'),
                    ('Palma africana o de aceite', 'STRATEGIC CROPS'),
                    ('Papa', 'VEGETABLES'),
                    ('Papaya', 'STRATEGIC CROPS'),
                    ('Pastos y praderas', 'EXTENSIVE CROPS'),
                    ('Pepino', 'VEGETABLES'),
                    ('Pimiento', 'VEGETABLES'),
                    ('Piña', 'OTHERS'),
                    ('Plátano', 'STRATEGIC CROPS'),
                    ('Rábano', 'OTHERS'),
                    ('Rosa', 'FLOWERS'),
                    ('Sandía', 'VEGETABLES'),
                    ('Semilla de maíz grano', 'RM GRAINS'),
                    ('Semilla de trigo grano', 'RM GRAINS'),
                    ('Sorgo forrajero en verde', 'EXTENSIVE CROPS'),
                    ('Sorgo grano', 'RM GRAINS'),
                    ('Soya', 'OTHERS'),
                    ('Tabaco', 'OTHERS'),
                    ('Tomate rojo (jitomate)', 'VEGETABLES'),
                    ('Tomate verde', 'VEGETABLES'),
                    ('Toronja (pomelo)', 'STRATEGIC CROPS'),
                    ('Trigo forrajero verde', 'EXTENSIVE CROPS'),
                    ('Trigo grano', 'RM GRAINS'),
                    ('Uva', 'STRATEGIC CROPS'),
                    ('Zanahoria', 'VEGETABLES'),
                    ('Zarzamora', 'COMMODITY CROPS');

                INSERT INTO "GruposCultivo" ("Nombre")
                SELECT DISTINCT mapa."Grupo"
                FROM "_CropGroupMap" AS mapa
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "GruposCultivo" AS grupo
                    WHERE grupo."Nombre" = mapa."Grupo"
                );

                WITH cultivosDuplicados AS (
                    SELECT
                        cultivo."Id",
                        ROW_NUMBER() OVER (
                            PARTITION BY UPPER(BTRIM(cultivo."Nombre"))
                            ORDER BY cultivo."Id"
                        ) AS numero
                    FROM "Cultivos" AS cultivo
                    INNER JOIN "_CropGroupMap" AS mapa
                        ON UPPER(BTRIM(cultivo."Nombre")) = UPPER(BTRIM(mapa."Cultivo"))
                )
                DELETE FROM "Cultivos" AS cultivo
                USING cultivosDuplicados AS duplicado
                WHERE cultivo."Id" = duplicado."Id"
                    AND duplicado.numero > 1;

                UPDATE "Cultivos" AS cultivo
                SET
                    "Nombre" = mapa."Cultivo",
                    "GrupoCultivoId" = grupo."Id"
                FROM "_CropGroupMap" AS mapa
                INNER JOIN "GruposCultivo" AS grupo
                    ON grupo."Nombre" = mapa."Grupo"
                WHERE UPPER(BTRIM(cultivo."Nombre")) = UPPER(BTRIM(mapa."Cultivo"));

                INSERT INTO "Cultivos" ("Nombre", "GrupoCultivoId", "Activo")
                SELECT mapa."Cultivo", grupo."Id", TRUE
                FROM "_CropGroupMap" AS mapa
                INNER JOIN "GruposCultivo" AS grupo
                    ON grupo."Nombre" = mapa."Grupo"
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "Cultivos" AS cultivo
                    WHERE UPPER(BTRIM(cultivo."Nombre")) = UPPER(BTRIM(mapa."Cultivo"))
                );

                DELETE FROM "GruposCultivo" AS grupo
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "Cultivos" AS cultivo
                    WHERE cultivo."GrupoCultivoId" = grupo."Id"
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new InvalidOperationException(
                "La normalización del catálogo no se puede revertir porque las asignaciones anteriores no se conservaron.");
        }
    }
}
