using NewStar.Core.Models;

namespace NewStar.Core.Services;

/// <summary>Lista inicial de peças comuns de TV Smart e micro-ondas. Preços são estimativas de referência; ajuste ao seu fornecedor.</summary>
public static class PartCatalog
{
    static Part P(string sku, string name, string cat, string compat, decimal cost, decimal sale, int min = 2) =>
        new() { Sku = sku, Name = name, Category = cat, CompatibleEquipments = compat, CostPrice = cost, SalePrice = sale, MinStock = min, StockQuantity = 0, Unit = "UN", Location = "Bancada" };

    public static List<Part> Items() => new()
    {
        // TV Smart
        P("TV-001", "Placa fonte TV Smart LED 32\"", "TV", "TV Smart LED 32\"", 95, 180),
        P("TV-002", "Placa fonte TV Smart LED 43\"", "TV", "TV Smart LED 43\"", 120, 230),
        P("TV-003", "Placa principal (main board) TV Smart 32\"", "TV", "TV Smart LED 32\"", 140, 270),
        P("TV-004", "Placa principal (main board) TV Smart 43\"", "TV", "TV Smart LED 43\"", 180, 340),
        P("TV-005", "Placa T-CON TV Smart 43\"/50\"", "TV", "TV Smart LED 43\" e 50\"", 85, 165),
        P("TV-006", "Barra de LED backlight 32\" (jogo)", "TV", "TV Smart LED 32\"", 35, 90),
        P("TV-007", "Barra de LED backlight 43\" (jogo)", "TV", "TV Smart LED 43\"", 55, 130),
        P("TV-008", "Display / tela LCD 32\"", "TV", "TV Smart LED 32\"", 320, 520, 1),
        P("TV-009", "Módulo Wi-Fi / Bluetooth TV Smart", "TV", "TV Smart (várias marcas)", 28, 70),
        P("TV-010", "Controle remoto universal TV Smart", "TV", "TV Smart (várias marcas)", 12, 35, 5),

        // Micro-ondas
        P("MO-001", "Magnetron micro-ondas 2M214", "Micro-ondas", "Micro-ondas 20 a 30 L", 75, 150),
        P("MO-002", "Capacitor de alta tensão 0,95 µF 2100V", "Micro-ondas", "Micro-ondas (universal)", 14, 40, 3),
        P("MO-003", "Diodo de alta tensão micro-ondas", "Micro-ondas", "Micro-ondas (universal)", 8, 25, 3),
        P("MO-004", "Transformador de alta tensão micro-ondas", "Micro-ondas", "Micro-ondas 20 a 30 L", 110, 210),
        P("MO-005", "Placa de comando (módulo eletrônico) micro-ondas", "Micro-ondas", "Micro-ondas (várias marcas)", 85, 170),
        P("MO-006", "Motor do prato giratório", "Micro-ondas", "Micro-ondas (universal)", 18, 50),
        P("MO-007", "Fusível de alta tensão 20A 5kV", "Micro-ondas", "Micro-ondas (universal)", 6, 20, 5),
        P("MO-008", "Fusível térmico (termostato) 150°C", "Micro-ondas", "Micro-ondas (universal)", 5, 18, 5),
        P("MO-009", "Micro-switch de porta (jogo com 3)", "Micro-ondas", "Micro-ondas (universal)", 15, 40),
        P("MO-010", "Prato de vidro giratório 27 cm", "Micro-ondas", "Micro-ondas 20 a 30 L", 20, 55),
    };
}
