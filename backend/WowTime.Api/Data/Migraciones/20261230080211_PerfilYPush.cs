using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WowTime.Api.Data.Migraciones
{
    /// <inheritdoc />
    public partial class PerfilYPush : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "AvisosSilenciados",
                table: "Usuarios",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<string>(
                name: "Tema",
                table: "Usuarios",
                type: "text",
                nullable: false,
                defaultValue: "auto");

            migrationBuilder.AddColumn<string>(
                name: "Dispositivo",
                table: "TokensRenovacion",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InicioSesion",
                table: "TokensRenovacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SesionId",
                table: "TokensRenovacion",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<bool>(
                name: "PushPendiente",
                table: "Notificaciones",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "SuscripcionesPush",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    SesionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Endpoint = table.Column<string>(type: "text", nullable: false),
                    P256dh = table.Column<string>(type: "text", nullable: false),
                    Auth = table.Column<string>(type: "text", nullable: false),
                    Dispositivo = table.Column<string>(type: "text", nullable: true),
                    CreadaEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UltimoEnvio = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuscripcionesPush", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SuscripcionesPush_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TokensRenovacion_UsuarioId_SesionId",
                table: "TokensRenovacion",
                columns: new[] { "UsuarioId", "SesionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Notificaciones_PushPendiente",
                table: "Notificaciones",
                column: "PushPendiente",
                filter: "\"PushPendiente\"");

            migrationBuilder.CreateIndex(
                name: "IX_SuscripcionesPush_Endpoint",
                table: "SuscripcionesPush",
                column: "Endpoint",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SuscripcionesPush_UsuarioId",
                table: "SuscripcionesPush",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SuscripcionesPush");

            migrationBuilder.DropIndex(
                name: "IX_TokensRenovacion_UsuarioId_SesionId",
                table: "TokensRenovacion");

            migrationBuilder.DropIndex(
                name: "IX_Notificaciones_PushPendiente",
                table: "Notificaciones");

            migrationBuilder.DropColumn(
                name: "AvisosSilenciados",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "Tema",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "Dispositivo",
                table: "TokensRenovacion");

            migrationBuilder.DropColumn(
                name: "InicioSesion",
                table: "TokensRenovacion");

            migrationBuilder.DropColumn(
                name: "SesionId",
                table: "TokensRenovacion");

            migrationBuilder.DropColumn(
                name: "PushPendiente",
                table: "Notificaciones");
        }
    }
}
