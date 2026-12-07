using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OroControl.AccesoDatos.Migraciones
{
    /// <inheritdoc />
    public partial class UsuariosCajaDiaria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UsuarioId",
                table: "Venta",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsuarioId",
                table: "Proveedor",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsuarioId",
                table: "PaqueteImportado",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsuarioId",
                table: "Lote",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsuarioId",
                table: "Gasto",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsuarioId",
                table: "Comprador",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsuarioAnulacionId",
                table: "Compra",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsuarioId",
                table: "Compra",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CajaDiaId",
                table: "CajaMovimiento",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsuarioId",
                table: "CajaMovimiento",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Usuario",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    NombreUsuario = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    NombreCompleto = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    HashClave = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Rol = table.Column<int>(type: "INTEGER", nullable: false),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UltimoIngreso = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuario", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CajaDia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Fecha = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Estado = table.Column<int>(type: "INTEGER", nullable: false),
                    FechaApertura = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SaldoAnterior = table.Column<string>(type: "TEXT", nullable: false),
                    MontoApertura = table.Column<string>(type: "TEXT", nullable: false),
                    FechaCierre = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SaldoEsperado = table.Column<string>(type: "TEXT", nullable: true),
                    MontoContado = table.Column<string>(type: "TEXT", nullable: true),
                    Diferencia = table.Column<string>(type: "TEXT", nullable: true),
                    Observacion = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    UsuarioId = table.Column<int>(type: "INTEGER", nullable: true),
                    UsuarioCierreId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CajaDia", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CajaDia_Usuario_UsuarioCierreId",
                        column: x => x.UsuarioCierreId,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CajaDia_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Venta_UsuarioId",
                table: "Venta",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Proveedor_UsuarioId",
                table: "Proveedor",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_PaqueteImportado_UsuarioId",
                table: "PaqueteImportado",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Lote_UsuarioId",
                table: "Lote",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Gasto_UsuarioId",
                table: "Gasto",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Comprador_UsuarioId",
                table: "Comprador",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Compra_UsuarioAnulacionId",
                table: "Compra",
                column: "UsuarioAnulacionId");

            migrationBuilder.CreateIndex(
                name: "IX_Compra_UsuarioId",
                table: "Compra",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_CajaMovimiento_CajaDiaId",
                table: "CajaMovimiento",
                column: "CajaDiaId");

            migrationBuilder.CreateIndex(
                name: "IX_CajaMovimiento_UsuarioId",
                table: "CajaMovimiento",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_CajaDia_UsuarioCierreId",
                table: "CajaDia",
                column: "UsuarioCierreId");

            migrationBuilder.CreateIndex(
                name: "IX_CajaDia_UsuarioId",
                table: "CajaDia",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "UQ_CajaDia_Fecha",
                table: "CajaDia",
                column: "Fecha",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_CajaDia_UnaAbierta",
                table: "CajaDia",
                column: "Estado",
                unique: true,
                filter: "Estado = 1");

            migrationBuilder.CreateIndex(
                name: "UQ_Usuario_NombreUsuario",
                table: "Usuario",
                column: "NombreUsuario",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_CajaMovimiento_CajaDia_CajaDiaId",
                table: "CajaMovimiento",
                column: "CajaDiaId",
                principalTable: "CajaDia",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CajaMovimiento_Usuario_UsuarioId",
                table: "CajaMovimiento",
                column: "UsuarioId",
                principalTable: "Usuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Compra_Usuario_UsuarioAnulacionId",
                table: "Compra",
                column: "UsuarioAnulacionId",
                principalTable: "Usuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Compra_Usuario_UsuarioId",
                table: "Compra",
                column: "UsuarioId",
                principalTable: "Usuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Comprador_Usuario_UsuarioId",
                table: "Comprador",
                column: "UsuarioId",
                principalTable: "Usuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Gasto_Usuario_UsuarioId",
                table: "Gasto",
                column: "UsuarioId",
                principalTable: "Usuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Lote_Usuario_UsuarioId",
                table: "Lote",
                column: "UsuarioId",
                principalTable: "Usuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaqueteImportado_Usuario_UsuarioId",
                table: "PaqueteImportado",
                column: "UsuarioId",
                principalTable: "Usuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Proveedor_Usuario_UsuarioId",
                table: "Proveedor",
                column: "UsuarioId",
                principalTable: "Usuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Venta_Usuario_UsuarioId",
                table: "Venta",
                column: "UsuarioId",
                principalTable: "Usuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CajaMovimiento_CajaDia_CajaDiaId",
                table: "CajaMovimiento");

            migrationBuilder.DropForeignKey(
                name: "FK_CajaMovimiento_Usuario_UsuarioId",
                table: "CajaMovimiento");

            migrationBuilder.DropForeignKey(
                name: "FK_Compra_Usuario_UsuarioAnulacionId",
                table: "Compra");

            migrationBuilder.DropForeignKey(
                name: "FK_Compra_Usuario_UsuarioId",
                table: "Compra");

            migrationBuilder.DropForeignKey(
                name: "FK_Comprador_Usuario_UsuarioId",
                table: "Comprador");

            migrationBuilder.DropForeignKey(
                name: "FK_Gasto_Usuario_UsuarioId",
                table: "Gasto");

            migrationBuilder.DropForeignKey(
                name: "FK_Lote_Usuario_UsuarioId",
                table: "Lote");

            migrationBuilder.DropForeignKey(
                name: "FK_PaqueteImportado_Usuario_UsuarioId",
                table: "PaqueteImportado");

            migrationBuilder.DropForeignKey(
                name: "FK_Proveedor_Usuario_UsuarioId",
                table: "Proveedor");

            migrationBuilder.DropForeignKey(
                name: "FK_Venta_Usuario_UsuarioId",
                table: "Venta");

            migrationBuilder.DropTable(
                name: "CajaDia");

            migrationBuilder.DropTable(
                name: "Usuario");

            migrationBuilder.DropIndex(
                name: "IX_Venta_UsuarioId",
                table: "Venta");

            migrationBuilder.DropIndex(
                name: "IX_Proveedor_UsuarioId",
                table: "Proveedor");

            migrationBuilder.DropIndex(
                name: "IX_PaqueteImportado_UsuarioId",
                table: "PaqueteImportado");

            migrationBuilder.DropIndex(
                name: "IX_Lote_UsuarioId",
                table: "Lote");

            migrationBuilder.DropIndex(
                name: "IX_Gasto_UsuarioId",
                table: "Gasto");

            migrationBuilder.DropIndex(
                name: "IX_Comprador_UsuarioId",
                table: "Comprador");

            migrationBuilder.DropIndex(
                name: "IX_Compra_UsuarioAnulacionId",
                table: "Compra");

            migrationBuilder.DropIndex(
                name: "IX_Compra_UsuarioId",
                table: "Compra");

            migrationBuilder.DropIndex(
                name: "IX_CajaMovimiento_CajaDiaId",
                table: "CajaMovimiento");

            migrationBuilder.DropIndex(
                name: "IX_CajaMovimiento_UsuarioId",
                table: "CajaMovimiento");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "Venta");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "Proveedor");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "PaqueteImportado");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "Lote");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "Gasto");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "Comprador");

            migrationBuilder.DropColumn(
                name: "UsuarioAnulacionId",
                table: "Compra");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "Compra");

            migrationBuilder.DropColumn(
                name: "CajaDiaId",
                table: "CajaMovimiento");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "CajaMovimiento");
        }
    }
}
