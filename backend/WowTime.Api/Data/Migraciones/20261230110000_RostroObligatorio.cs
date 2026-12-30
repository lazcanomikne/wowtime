using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WowTime.Api.Data.Migraciones
{
    /// <summary>El reconocimiento facial pasa a ser la regla para checar desde la app. No cambia el modelo, solo los esquemas existentes.</summary>
    [DbContext(typeof(AppDb))]
    [Migration("20261230110000_RostroObligatorio")]
    public class RostroObligatorio : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""UPDATE "Esquemas" SET "RequiereRostro" = TRUE WHERE "RegistroPermitido" IN ('App', 'TerminalYApp');""");

        // Los valores anteriores no se guardan: al revertir no se cambia nada
        protected override void Down(MigrationBuilder migrationBuilder) { }
    }
}
