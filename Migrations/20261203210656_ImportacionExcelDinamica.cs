using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CotizadorIA.Migrations
{
    /// <inheritdoc />
    public partial class ImportacionExcelDinamica : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Importaciones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Usuario = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    Entidad = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NombreArchivo = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ColumnasJson = table.Column<string>(type: "text", nullable: false),
                    MapeoJson = table.Column<string>(type: "text", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RegistrosCreados = table.Column<int>(type: "integer", nullable: false),
                    RegistrosActualizados = table.Column<int>(type: "integer", nullable: false),
                    RegistrosConError = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Importaciones", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ImportacionPerfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Usuario = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    Entidad = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MapeoJson = table.Column<string>(type: "text", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportacionPerfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ImportacionFilas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ImportacionCargaId = table.Column<int>(type: "integer", nullable: false),
                    NumeroFila = table.Column<int>(type: "integer", nullable: false),
                    DatosOrigenJson = table.Column<string>(type: "text", nullable: false),
                    DatosJson = table.Column<string>(type: "text", nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ErrorJson = table.Column<string>(type: "text", nullable: true),
                    EntidadId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportacionFilas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ImportacionFilas_Importaciones_ImportacionCargaId",
                        column: x => x.ImportacionCargaId,
                        principalTable: "Importaciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ImportacionFilas_ImportacionCargaId_NumeroFila",
                table: "ImportacionFilas",
                columns: new[] { "ImportacionCargaId", "NumeroFila" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImportacionPerfiles_Usuario_Entidad_Nombre",
                table: "ImportacionPerfiles",
                columns: new[] { "Usuario", "Entidad", "Nombre" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImportacionFilas");

            migrationBuilder.DropTable(
                name: "ImportacionPerfiles");

            migrationBuilder.DropTable(
                name: "Importaciones");
        }
    }
}
