using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OroControl.AccesoDatos.Migraciones
{
    /// <inheritdoc />
    public partial class CompraDescuentoPorcentaje : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DescuentoPorcentaje",
                table: "Compra",
                type: "TEXT",
                nullable: false,
                defaultValue: "0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DescuentoPorcentaje",
                table: "Compra");
        }
    }
}
