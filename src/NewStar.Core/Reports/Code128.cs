using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace NewStar.Core.Reports;

/// <summary>Código de barras Code 128 (subconjunto B, ASCII 32–126) desenhado com QuestPDF, sem dependências extras.</summary>
public static class Code128
{
    // Larguras (barra,espaço,barra,espaço,barra,espaço) dos símbolos 0..105 + STOP(106)
    static readonly string[] Patterns =
    {
        "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213",
        "221312","231212","112232","122132","122231","113222","123122","123221","223211","221132",
        "221231","213212","223112","312131","311222","321122","321221","312212","322112","322211",
        "212123","212321","232121","111323","131123","131321","112313","132113","132311","211313",
        "231113","231311","112133","112331","132131","113123","113321","133121","313121","211331",
        "231131","213113","213311","213131","311123","311321","331121","312113","312311","332111",
        "314111","221411","431111","111224","111422","121124","121421","141122","141221","112214",
        "112412","122114","122411","142112","142211","241211","221114","413111","241112","134111",
        "111242","121142","121241","114212","124112","124211","411212","421112","421211","212141",
        "214121","412121","111143","111341","131141","114113","114311","411113","411311","113141",
        "114131","311141","411131","211412","211214","211232","2331112"
    };

    /// <summary>Sequência de larguras de módulo, alternando barra/espaço, começando por barra.</summary>
    public static List<int> Modules(string text)
    {
        var codes = new List<int> { 104 }; // START B
        foreach (var ch in text) codes.Add(ch is >= ' ' and <= '~' ? ch - 32 : '?' - 32);
        long sum = codes[0];
        for (int i = 1; i < codes.Count; i++) sum += (long)codes[i] * i;
        codes.Add((int)(sum % 103));
        codes.Add(106); // STOP
        return codes.SelectMany(c => Patterns[c].Select(d => d - '0')).ToList();
    }

    /// <summary>Desenha o código centralizado, com zona de silêncio de 10 módulos de cada lado.</summary>
    public static void Draw(IContainer container, string text, float width, float height)
    {
        var mods = Modules(text);
        float unit = width / (mods.Sum() + 20);
        container.AlignCenter().Height(height).Width(width).Row(row =>
        {
            row.ConstantItem(unit * 10);
            for (int i = 0; i < mods.Count; i++)
            {
                var item = row.ConstantItem(unit * mods[i]);
                if (i % 2 == 0) item.Background("#000000");
            }
            row.ConstantItem(unit * 10);
        });
    }
}
