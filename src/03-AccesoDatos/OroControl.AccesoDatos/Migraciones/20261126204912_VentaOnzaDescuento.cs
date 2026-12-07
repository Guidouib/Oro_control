using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OroControl.AccesoDatos.Migraciones
{
    /// <inheritdoc />
    public partial class VentaOnzaDescuento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CotizacionOnzaUsd",
                table: "Venta",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DescuentoPorcentaje",
                table: "Venta",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CotizacionOnzaUsd",
                table: "Venta");

            migrationBuilder.DropColumn(
                name: "DescuentoPorcentaje",
                table: "Venta");
        }
    }
}
