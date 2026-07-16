using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NicaRunner.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RaceJudgeInvitationStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "InvitedAt",
                table: "RaceJudges",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "InvitedByUserId",
                table: "RaceJudges",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RespondedAt",
                table: "RaceJudges",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "RaceJudges",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Mismo origen que FixPostgresDateTimeColumns: esta migración se generó
            // con Sqlite activo, así que InvitedAt/RespondedAt quedaron anotadas como
            // "TEXT" — válido en Postgres como columna de texto plano, pero Npgsql no
            // puede leerla como DateTime (InvalidCastException en cualquier SELECT).
            // Como esta migración todavía no se aplicó en ningún entorno, se corrige
            // aquí mismo en vez de dejar el bug y arreglarlo después con una migración
            // de corrección aparte.
            if (migrationBuilder.ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                // InvitedAt se agregó con un defaultValue literal (ver AddColumn arriba),
                // así que Postgres le crea un DEFAULT en texto. ALTER COLUMN TYPE no puede
                // castear automáticamente ese DEFAULT de text a timestamp (error 42804:
                // "default for column ... cannot be cast automatically") — hay que
                // soltarlo antes de cambiar el tipo. No hace falta reponerlo después: el
                // dominio siempre setea InvitedAt en código (= DateTime.UtcNow) y el
                // backfill de abajo lo rellena para las filas existentes. RespondedAt no
                // tiene defaultValue en el AddColumn, así que no le sale este problema.
                migrationBuilder.Sql(
                    "ALTER TABLE \"RaceJudges\" ALTER COLUMN \"InvitedAt\" DROP DEFAULT;");
                migrationBuilder.Sql(
                    "ALTER TABLE \"RaceJudges\" ALTER COLUMN \"InvitedAt\" TYPE timestamp without time zone " +
                    "USING \"InvitedAt\"::timestamp without time zone;");
                migrationBuilder.Sql(
                    "ALTER TABLE \"RaceJudges\" ALTER COLUMN \"RespondedAt\" TYPE timestamp without time zone " +
                    "USING \"RespondedAt\"::timestamp without time zone;");
            }

            // Los RaceJudge existentes se crearon bajo el modelo anterior de "unión
            // instantánea" (sin invitación): ya están efectivamente unidos a la carrera,
            // así que el backfill los marca como Accepted (no Invited) para no romper
            // el filtrado por Status ni disparar notificaciones de invitación pendiente
            // (tarea A7) sobre jueces que ya forman parte de la carrera.
            migrationBuilder.Sql(
                "UPDATE \"RaceJudges\" SET \"Status\" = 1, \"InvitedAt\" = \"JoinedAt\", \"RespondedAt\" = \"JoinedAt\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InvitedAt",
                table: "RaceJudges");

            migrationBuilder.DropColumn(
                name: "InvitedByUserId",
                table: "RaceJudges");

            migrationBuilder.DropColumn(
                name: "RespondedAt",
                table: "RaceJudges");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "RaceJudges");
        }
    }
}
