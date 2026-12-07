using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OroControl.AccesoDatos.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CajaMovimiento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Fecha = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Tipo = table.Column<int>(type: "INTEGER", nullable: false),
                    ReferenciaId = table.Column<int>(type: "INTEGER", nullable: true),
                    Monto = table.Column<string>(type: "TEXT", nullable: false),
                    Saldo = table.Column<string>(type: "TEXT", nullable: false),
                    Glosa = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CajaMovimiento", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Comprador",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Observacion = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Comprador", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CotizacionAgregada",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Resolucion = table.Column<int>(type: "INTEGER", nullable: false),
                    FechaHora = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Apertura = table.Column<string>(type: "TEXT", nullable: false),
                    Maximo = table.Column<string>(type: "TEXT", nullable: false),
                    Minimo = table.Column<string>(type: "TEXT", nullable: false),
                    Cierre = table.Column<string>(type: "TEXT", nullable: false),
                    Muestras = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CotizacionAgregada", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CotizacionDiaria",
                columns: table => new
                {
                    Fecha = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    OnzaUsd = table.Column<string>(type: "TEXT", nullable: false),
                    TipoCambio = table.Column<string>(type: "TEXT", nullable: false),
                    Origen = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CotizacionDiaria", x => x.Fecha);
                });

            migrationBuilder.CreateTable(
                name: "CotizacionTick",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FechaHora = table.Column<DateTime>(type: "TEXT", nullable: false),
                    OnzaUsd = table.Column<string>(type: "TEXT", nullable: false),
                    Bid = table.Column<string>(type: "TEXT", nullable: true),
                    Ask = table.Column<string>(type: "TEXT", nullable: true),
                    TipoCambio = table.Column<string>(type: "TEXT", nullable: true),
                    Fuente = table.Column<string>(type: "TEXT", nullable: false),
                    Origen = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CotizacionTick", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Lote",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    FechaApertura = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FechaCierre = table.Column<DateTime>(type: "TEXT", nullable: true),
                    FechaEnViaje = table.Column<DateTime>(type: "TEXT", nullable: true),
                    FechaLiquidacion = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Estado = table.Column<int>(type: "INTEGER", nullable: false),
                    SpotSalidaUsd = table.Column<string>(type: "TEXT", nullable: true),
                    TipoCambioSalida = table.Column<string>(type: "TEXT", nullable: true),
                    Observacion = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lote", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PaqueteImportado",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Hash = table.Column<string>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", nullable: false),
                    CodigoLote = table.Column<string>(type: "TEXT", nullable: false),
                    FechaImportacion = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaqueteImportado", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Parametro",
                columns: table => new
                {
                    Clave = table.Column<string>(type: "TEXT", nullable: false),
                    Valor = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Parametro", x => x.Clave);
                });

            migrationBuilder.CreateTable(
                name: "Proveedor",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Documento = table.Column<string>(type: "TEXT", nullable: true),
                    Telefono = table.Column<string>(type: "TEXT", nullable: true),
                    Zona = table.Column<string>(type: "TEXT", nullable: true),
                    CodigoReinfo = table.Column<string>(type: "TEXT", nullable: true),
                    Confiable = table.Column<bool>(type: "INTEGER", nullable: false),
                    Observacion = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Proveedor", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Gasto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    LoteId = table.Column<int>(type: "INTEGER", nullable: false),
                    Fecha = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Categoria = table.Column<int>(type: "INTEGER", nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", nullable: true),
                    Monto = table.Column<string>(type: "TEXT", nullable: false),
                    Moneda = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    TipoCambio = table.Column<string>(type: "TEXT", nullable: false),
                    MontoBase = table.Column<string>(type: "TEXT", nullable: false),
                    OrigenRegistro = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Gasto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Gasto_Lote_LoteId",
                        column: x => x.LoteId,
                        principalTable: "Lote",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Venta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    LoteId = table.Column<int>(type: "INTEGER", nullable: false),
                    CompradorId = table.Column<int>(type: "INTEGER", nullable: false),
                    Fecha = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PesoEntregado = table.Column<string>(type: "TEXT", nullable: false),
                    LeyReal = table.Column<string>(type: "TEXT", nullable: false),
                    GramosFinosReales = table.Column<string>(type: "TEXT", nullable: false),
                    PrecioPorGramoFino = table.Column<string>(type: "TEXT", nullable: false),
                    Moneda = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    TipoCambio = table.Column<string>(type: "TEXT", nullable: false),
                    IngresoBruto = table.Column<string>(type: "TEXT", nullable: false),
                    IngresoBrutoBase = table.Column<string>(type: "TEXT", nullable: false),
                    NumeroComprobante = table.Column<string>(type: "TEXT", nullable: true),
                    OrigenRegistro = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Venta", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Venta_Comprador_CompradorId",
                        column: x => x.CompradorId,
                        principalTable: "Comprador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Venta_Lote_LoteId",
                        column: x => x.LoteId,
                        principalTable: "Lote",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Compra",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    LoteId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProveedorId = table.Column<int>(type: "INTEGER", nullable: false),
                    Fecha = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PesoBruto = table.Column<string>(type: "TEXT", nullable: false),
                    Ley = table.Column<string>(type: "TEXT", nullable: false),
                    MetodoLey = table.Column<int>(type: "INTEGER", nullable: false),
                    PrecioPorGramo = table.Column<string>(type: "TEXT", nullable: false),
                    Moneda = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    TipoCambio = table.Column<string>(type: "TEXT", nullable: false),
                    CotizacionOnzaUsd = table.Column<string>(type: "TEXT", nullable: true),
                    MontoPagado = table.Column<string>(type: "TEXT", nullable: false),
                    MontoPagadoBase = table.Column<string>(type: "TEXT", nullable: false),
                    GramosFinos = table.Column<string>(type: "TEXT", nullable: false),
                    CostoPorGramoFino = table.Column<string>(type: "TEXT", nullable: false),
                    Anulada = table.Column<bool>(type: "INTEGER", nullable: false),
                    FechaAnulacion = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MotivoAnulacion = table.Column<string>(type: "TEXT", nullable: true),
                    FotoRuta = table.Column<string>(type: "TEXT", nullable: true),
                    Observacion = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Compra", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Compra_Lote_LoteId",
                        column: x => x.LoteId,
                        principalTable: "Lote",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Compra_Proveedor_ProveedorId",
                        column: x => x.ProveedorId,
                        principalTable: "Proveedor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CajaMovimiento_Fecha",
                table: "CajaMovimiento",
                column: "Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_Compra_Fecha",
                table: "Compra",
                column: "Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_Compra_LoteId",
                table: "Compra",
                column: "LoteId");

            migrationBuilder.CreateIndex(
                name: "IX_Compra_ProveedorId",
                table: "Compra",
                column: "ProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_Comprador_Codigo",
                table: "Comprador",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Agr_ResFecha",
                table: "CotizacionAgregada",
                columns: new[] { "Resolucion", "FechaHora" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tick_Fecha",
                table: "CotizacionTick",
                column: "FechaHora");

            migrationBuilder.CreateIndex(
                name: "IX_Gasto_LoteId",
                table: "Gasto",
                column: "LoteId");

            migrationBuilder.CreateIndex(
                name: "IX_Lote_Codigo",
                table: "Lote",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Lote_Estado",
                table: "Lote",
                column: "Estado");

            migrationBuilder.CreateIndex(
                name: "IX_PaqueteImportado_Hash",
                table: "PaqueteImportado",
                column: "Hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Proveedor_Documento",
                table: "Proveedor",
                column: "Documento");

            migrationBuilder.CreateIndex(
                name: "IX_Venta_CompradorId",
                table: "Venta",
                column: "CompradorId");

            migrationBuilder.CreateIndex(
                name: "IX_Venta_LoteId",
                table: "Venta",
                column: "LoteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CajaMovimiento");

            migrationBuilder.DropTable(
                name: "Compra");

            migrationBuilder.DropTable(
                name: "CotizacionAgregada");

            migrationBuilder.DropTable(
                name: "CotizacionDiaria");

            migrationBuilder.DropTable(
                name: "CotizacionTick");

            migrationBuilder.DropTable(
                name: "Gasto");

            migrationBuilder.DropTable(
                name: "PaqueteImportado");

            migrationBuilder.DropTable(
                name: "Parametro");

            migrationBuilder.DropTable(
                name: "Venta");

            migrationBuilder.DropTable(
                name: "Proveedor");

            migrationBuilder.DropTable(
                name: "Comprador");

            migrationBuilder.DropTable(
                name: "Lote");
        }
    }
}
