using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

/// <summary>Tela "Sobre": o que é o sistema, como usar, atalhos, onde ficam os dados e créditos.</summary>
public sealed class AboutView : UserControl
{
    public AboutView()
    {
        var version = Assembly.GetEntryAssembly()?.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "1.0.0";
        var root = new StackPanel { MaxWidth = 820, HorizontalAlignment = HorizontalAlignment.Left };

        // --- Cabeçalho
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(new Image { Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/EletronicaNewStar;component/Assets/logo-icone.png")), Width = 64, Height = 64 });
        var titles = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = "Eletrônica New Star", FontSize = 22, FontWeight = FontWeights.Bold });
        titles.Children.Add(new TextBlock { Text = $"Sistema de gestão para assistência técnica • versão {version}", Style = Res("Hint") });
        titles.Children.Add(new TextBlock { Text = "Desenvolvido por Ivonildo Lima", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 0), Foreground = (Brush)Application.Current.Resources["Primary"] });
        head.Children.Add(titles);
        root.Children.Add(Dashboards.Section("Sobre o sistema", Wrap(head,
            Para("Sistema para a rotina da assistência técnica de TVs, micro-ondas e outros eletrônicos. Reúne em um só programa o cadastro de clientes e equipamentos, " +
                 "as ordens de serviço (OS) com orçamento e garantia, o caixa, o estoque de peças, o financeiro e a emissão de PDFs para impressão."),
            Para("Funciona sem internet: os dados ficam gravados neste computador, num banco de dados local."))));

        root.Children.Add(Dashboards.Section("Como usar no dia a dia", List(
            "1. Clientes e Equipamentos — cadastre o cliente e o aparelho (marca, modelo, defeito relatado). O botão \"Buscar CEP\" preenche o endereço quando há internet.",
            "2. Ordem de Serviço — abra a OS, anexe as fotos de entrada e imprima o comprovante de entrada (bobina 80 mm).",
            "3. Diagnóstico e orçamento — o técnico registra o laudo, as peças usadas (baixa automática no estoque) e a mão de obra. O orçamento em PDF vai para o cliente aprovar.",
            "4. Conclusão — ao concluir o serviço, avise o cliente. Ele tem 90 dias, a partir do aviso, para retirar o equipamento.",
            "5. Entrega e pagamento — com o caixa aberto, registre o recebimento (à vista, parcial ou parcelado) e entregue o aparelho. A garantia é gerada automaticamente.",
            "6. Caixa — abra o caixa no início do dia, faça sangrias e suprimentos quando necessário e feche com a conferência dos valores no fim do expediente.",
            "Estoque — controle entradas e saídas de peças; o leitor de código de barras USB digita no campo de busca e o Enter abre a peça.")));

        root.Children.Add(Dashboards.Section("Perfis de acesso", List(
            "Administrador — acesso total: dashboard, financeiro, técnicos, usuários, empresa e backup, exclusões.",
            "Atendente — ordens de serviço, caixa, clientes, equipamentos e estoque.",
            "Técnico — ordens de serviço (somente as dele), equipamentos e movimentação de estoque.")));

        root.Children.Add(Dashboards.Section("Dicas e atalhos", List(
            "Ctrl + 1 a 9 — abre as telas do menu na ordem em que aparecem.",
            "Ctrl + B — recolhe ou expande o menu lateral.",
            "Sua foto — clique no círculo ao lado do seu nome (no canto inferior do menu) para escolher uma imagem; clique com o botão direito para removê-la.",
            "Senha — use \"Alterar senha\" no menu sempre que quiser trocar a sua.")));

        root.Children.Add(Dashboards.Section("Seus dados e segurança", List(
            $"Local dos dados: {App.S.Paths.Root}",
            "O sistema faz uma cópia diária automática em \"backups\" (as 14 últimas). Em Empresa e Backup, configure também uma pasta externa (pen drive, HD externo ou nuvem): " +
            "a cópia completa (banco + fotos) é gravada nela uma vez por dia. Guarde backups fora do computador.",
            "Quem tem acesso à conta do Windows deste computador tem acesso aos dados — proteja-a com senha.")));

        root.Children.Add(Dashboards.Section("Créditos e licenças", List(
            "Desenvolvido por Ivonildo Lima.",
            "Construído com .NET 8 e WPF, SQLite, Dapper e BCrypt. PDFs gerados com QuestPDF (licença Community).")));

        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    static Style Res(string key) => (Style)Application.Current.Resources[key];

    static UIElement Para(string text) => new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), LineHeight = 20 };

    static UIElement List(params string[] lines)
    {
        var sp = new StackPanel();
        foreach (var l in lines) sp.Children.Add(Para(l));
        return sp;
    }

    static UIElement Wrap(params UIElement[] items)
    {
        var sp = new StackPanel();
        sp.Children.Add(items[0]);
        ((FrameworkElement)items[0]).Margin = new Thickness(0, 0, 0, 12);
        foreach (var i in items.Skip(1)) sp.Children.Add(i);
        return sp;
    }
}
