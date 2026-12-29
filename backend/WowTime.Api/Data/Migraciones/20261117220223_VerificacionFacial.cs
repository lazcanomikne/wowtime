using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WowTime.Api.Data.Migraciones
{
    /// <inheritdoc />
    public partial class VerificacionFacial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RostroVerificado",
                table: "Registros",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SimilitudRostro",
                table: "Registros",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiereRostro",
                table: "Esquemas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Rostros",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColaboradorId = table.Column<int>(type: "integer", nullable: false),
                    Descriptor = table.Column<float[]>(type: "real[]", nullable: false),
                    Modelo = table.Column<string>(type: "text", nullable: false),
                    FotoArchivoId = table.Column<int>(type: "integer", nullable: true),
                    Estado = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ConsentimientoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    VersionAviso = table.Column<string>(type: "text", nullable: false),
                    RevisadoPorUsuarioId = table.Column<int>(type: "integer", nullable: true),
                    RevisadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    MotivoRechazo = table.Column<string>(type: "text", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreadoPor = table.Column<int>(type: "integer", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ModificadoPor = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rostros", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Rostros_Colaboradores_ColaboradorId",
                        column: x => x.ColaboradorId,
                        principalTable: "Colaboradores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Rostros_ColaboradorId",
                table: "Rostros",
                column: "ColaboradorId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Rostros");

            migrationBuilder.DropColumn(
                name: "RostroVerificado",
                table: "Registros");

            migrationBuilder.DropColumn(
                name: "SimilitudRostro",
                table: "Registros");

            migrationBuilder.DropColumn(
                name: "RequiereRostro",
                table: "Esquemas");
        }
    }
}
