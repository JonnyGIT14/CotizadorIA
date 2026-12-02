using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CotizadorIA.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCatalogoCultivos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GruposCultivo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GruposCultivo", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Cultivos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    GrupoCultivoId = table.Column<int>(type: "integer", nullable: false),
                    Activo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cultivos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cultivos_GruposCultivo_GrupoCultivoId",
                        column: x => x.GrupoCultivoId,
                        principalTable: "GruposCultivo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cultivos_GrupoCultivoId",
                table: "Cultivos",
                column: "GrupoCultivoId");

            migrationBuilder.CreateIndex(
                name: "IX_Cultivos_Nombre_GrupoCultivoId",
                table: "Cultivos",
                columns: new[] { "Nombre", "GrupoCultivoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GruposCultivo_Nombre",
                table: "GruposCultivo",
                column: "Nombre",
                unique: true);

            migrationBuilder.Sql("""
                INSERT INTO "GruposCultivo" ("Nombre") VALUES
                    ('102-Hortalizas'),
                    ('104-Hortalizas'),
                    ('10-Frutales'),
                    ('111-Gramínea'),
                    ('112-Hortalizas'),
                    ('113 Oleaginosa'),
                    ('117-Frutales'),
                    ('11-Hortalizas'),
                    ('121-Forraje'),
                    ('123-Frutales (azul)'),
                    ('124-Frutales (rojo)'),
                    ('125-Hortalizas'),
                    ('128-Hortalizas'),
                    ('12-Raíces -Tubérculos'),
                    ('130-Gramínea'),
                    ('139-Uva'),
                    ('13-Hortalizas'),
                    ('141-Forraje'),
                    ('142-Leguminosa'),
                    ('14-Hortalizas'),
                    ('150-Hortaliza'),
                    ('15-Raíces y tubérculos'),
                    ('165-Frutales'),
                    ('16-leguminosa'),
                    ('17-Ornamental'),
                    ('184-Gramínea'),
                    ('186-Leguminosa'),
                    ('188-Graminea'),
                    ('18-Ornamental'),
                    ('195-Agave'),
                    ('196-Hortalizas'),
                    ('197-Frutales'),
                    ('198-Frutales'),
                    ('1-Hortalizas'),
                    ('202 Aloe Vera'),
                    ('202-Aromática/Medicinal'),
                    ('203-Hortalizas'),
                    ('204-Hortalizas'),
                    ('20-Ornamental'),
                    ('25-Oleaginosa'),
                    ('26-Gramínea'),
                    ('27-Gramínea'),
                    ('28-Gramínea'),
                    ('28-Hortalizas'),
                    ('29-Oleaginosa'),
                    ('30-Leguminosa'),
                    ('31-Leguminosa'),
                    ('32-Aromática/Medicinal'),
                    ('37-Frutales'),
                    ('39-Frutales'),
                    ('3-Hortalizas'),
                    ('41-Frutales'),
                    ('44-Frutales'),
                    ('46-Frutales'),
                    ('47-Frutales'),
                    ('49-Frutales'),
                    ('4-Frutales'),
                    ('52-Frutales'),
                    ('55-Frutales'),
                    ('56-Frutales'),
                    ('57-Frutales'),
                    ('58-Frutales'),
                    ('5-Hortalizas'),
                    ('62-Frutales'),
                    ('63-Frutales'),
                    ('64-Frutales'),
                    ('65-Frutales'),
                    ('67-Frutales'),
                    ('68-Oleaginosa'),
                    ('69-Frutales'),
                    ('6-Raíces y tubérculos'),
                    ('70-Frutales'),
                    ('72-Frutales'),
                    ('7-Hortaliza'),
                    ('86-Frutales'),
                    ('8-Hortaliza'),
                    ('97-Hortalizas'),
                    ('99-Gramínea'),
                    ('99-Other'),
                    ('99-Raíces y Tubérculos'),
                    ('9-Hortalizas');

                INSERT INTO "Cultivos" ("Nombre", "GrupoCultivoId", "Activo")
                SELECT DISTINCT seed."Nombre", grupo."Id", TRUE
                FROM (VALUES
                    ('Aceituna', '41-Frutales'),
                    ('Agave', '195-Agave'),
                    ('Aguacate', '56-Frutales'),
                    ('Ajo', '104-Hortalizas'),
                    ('Ajonjolí', '113 Oleaginosa'),
                    ('Alfalfa achicalada', '121-Forraje'),
                    ('Alfalfa verde', '121-Forraje'),
                    ('Algodón hueso', '25-Oleaginosa'),
                    ('Aloe Vera', '202 Aloe Vera'),
                    ('Apio', '128-Hortalizas'),
                    ('Arándano', '123-Frutales (azul)'),
                    ('Arándano moras', '124-Frutales (rojo)'),
                    ('Arroz', '188-Graminea'),
                    ('Avena forrajera en verde', '141-Forraje'),
                    ('Avena forrajera verde', '141-Forraje'),
                    ('Avena grano', '99-Gramínea'),
                    ('Berenjena', '7-Hortaliza'),
                    ('Betabel', '112-Hortalizas'),
                    ('Brócoli', '125-Hortalizas'),
                    ('Cacahuate', '31-Leguminosa'),
                    ('Cacao', '70-Frutales'),
                    ('Café', '65-Frutales'),
                    ('Café Arábigo', '198-Frutales'),
                    ('Café cereza', '198-Frutales'),
                    ('Café Conilón', '197-Frutales'),
                    ('Calabacita', '11-Hortalizas'),
                    ('Calabaza', '150-Hortaliza'),
                    ('Camote', '15-Raíces y tubérculos'),
                    ('Caña de azúcar', '26-Gramínea'),
                    ('Cártamo', '29-Oleaginosa'),
                    ('Cebada forrajera en verde', '141-Forraje'),
                    ('Cebada grano', '99-Gramínea'),
                    ('Cebolla', '8-Hortaliza'),
                    ('Chícharo', '142-Leguminosa'),
                    ('Chile habanero', '203-Hortalizas'),
                    ('Chile Jalapeno', '204-Hortalizas'),
                    ('Chile seco', '102-Hortalizas'),
                    ('Chile verde', '102-Hortalizas'),
                    ('Ciruela', '39-Frutales'),
                    ('Coco', '69-Frutales'),
                    ('Col', '14-Hortalizas'),
                    ('Col (repollo)', '112-Hortalizas'),
                    ('Coliflor', '196-Hortalizas'),
                    ('Crisantemo', '20-Ornamental'),
                    ('Dátil', '117-Frutales'),
                    ('Durazno', '44-Frutales'),
                    ('Ejote', '142-Leguminosa'),
                    ('Elote', '28-Hortalizas'),
                    ('Espárrago', '9-Hortalizas'),
                    ('Espinaca', '112-Hortalizas'),
                    ('Frambuesa', '47-Frutales'),
                    ('Fresa', '10-Frutales'),
                    ('Frijol', '16-leguminosa'),
                    ('Garbanzo forrajero', '141-Forraje'),
                    ('Garbanzo grano', '30-Leguminosa'),
                    ('Girasol', '29-Oleaginosa'),
                    ('Gladiola', '17-Ornamental'),
                    ('Guayaba', '86-Frutales'),
                    ('Haba', '142-Leguminosa'),
                    ('Higo', '49-Frutales'),
                    ('Hortalizas', '112-Hortalizas'),
                    ('Jícama', '99-Other'),
                    ('Lechuga', '13-Hortalizas'),
                    ('Lima', '64-Frutales'),
                    ('Limón', '63-Frutales'),
                    ('Maguey', '99-Other'),
                    ('Maíz forrajero en verde', '141-Forraje'),
                    ('Maíz grano', '130-Gramínea'),
                    ('Maíz grano', '28-Gramínea'),
                    ('Mandarina', '64-Frutales'),
                    ('Mango', '57-Frutales'),
                    ('Manzana', '37-Frutales'),
                    ('Melón', '4-Frutales'),
                    ('Naranja', '55-Frutales'),
                    ('Nochebuena', '99-Other'),
                    ('Nopal', '99-Other'),
                    ('Nuez', '165-Frutales'),
                    ('Nuez Pecanera', '52-Frutales'),
                    ('Orquídea', '99-Other'),
                    ('Otro', '99-Other'),
                    ('Palma africana o de aceite', '68-Oleaginosa'),
                    ('Papa', '6-Raíces y tubérculos'),
                    ('Papaya', '67-Frutales'),
                    ('Pastos y praderas', '141-Forraje'),
                    ('Pepino', '3-Hortalizas'),
                    ('Pimiento', '97-Hortalizas'),
                    ('Piña', '72-Frutales'),
                    ('Plátano', '58-Frutales'),
                    ('Rábano', '99-Raíces y Tubérculos'),
                    ('Rosa', '18-Ornamental'),
                    ('Sábila', '202-Aromática/Medicinal'),
                    ('Sandía', '5-Hortalizas'),
                    ('Semilla de maíz grano', '27-Gramínea'),
                    ('Semilla de trigo grano', '184-Gramínea'),
                    ('Sorgo forrajero en verde', '141-Forraje'),
                    ('Sorgo grano', '111-Gramínea'),
                    ('Soya', '186-Leguminosa'),
                    ('Tabaco', '32-Aromática/Medicinal'),
                    ('Tomate rojo (jitomate)', '1-Hortalizas'),
                    ('Tomate verde', '1-Hortalizas'),
                    ('Toronja (pomelo)', '62-Frutales'),
                    ('Trigo forrajero verde', '141-Forraje'),
                    ('Trigo grano', '184-Gramínea'),
                    ('Uva', '139-Uva'),
                    ('Zanahoria', '12-Raíces -Tubérculos'),
                    ('Zarzamora', '46-Frutales')
                ) AS seed("Nombre", "Grupo")
                INNER JOIN "GruposCultivo" AS grupo ON grupo."Nombre" = seed."Grupo";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Cultivos");

            migrationBuilder.DropTable(
                name: "GruposCultivo");
        }
    }
}
