using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NewStar.Core.Models;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

public partial class MainWindow : Window
{
    sealed record Route(string Id, string Label, string Section, string[] Roles, Func<UserControl> Create, string Icon);

    readonly List<Route> _routes;
    readonly Dictionary<string, Button> _buttons = new();
    readonly List<TextBlock> _navLabels = new();
    readonly List<(TextBlock Title, Border Line)> _sections = new();
    bool _collapsed;
    readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(20) };

    public static MainWindow? Current { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        Current = this;
        Loaded += (_, _) => { if (App.Warn is { } w && App.User.Role == Roles.Admin) { App.Warn = null; Ui.Error(w); } };
        string[] all = { Roles.Admin, Roles.Atendente, Roles.Tecnico };
        string[] front = { Roles.Admin, Roles.Atendente };
        string[] admin = { Roles.Admin };
        _routes = new List<Route>
        {
            new("dashboard", "Dashboard", "Visão Geral", admin, () => new DashboardView(), "\uE9D9"),
            new("os", "Ordens de Serviço", "Operação", all, () => new ServiceOrdersView(), "\uE77F"),
            new("caixa", "Caixa", "Operação", front, () => new CashierView(), "\uE8C7"),
            new("clientes", "Clientes", "Operação", front, () => new CustomersView(), "\uE716"),
            new("equipamentos", "Equipamentos", "Operação", all, () => new EquipmentsView(), "\uE7F4"),
            new("estoque", "Estoque de Peças", "Recursos", all, () => new PartsView(), "\uE7B8"),
            new("tecnicos", "Técnicos", "Recursos", admin, () => new TechniciansView(), "\uE90F"),
            new("financeiro", "Financeiro & Garantia", "Gestão", admin, () => new FinancialView(), "\uE825"),
            new("usuarios", "Usuários & Acessos", "Administração", admin, () => new UsersView(), "\uE72E"),
            new("config", "Empresa e Backup", "Administração", admin, () => new SettingsView(), "\uE713"),
            new("sobre", "Sobre o Sistema", "Ajuda", all, () => new AboutView(), "\uE946"),
        };

        var user = App.User;
        UserName.Text = user.Name;
        UserRole.Text = user.RoleLabel;
        UserInitials.Text = string.Concat(user.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0])));
        ShowAvatar();
        var allowed = _routes.Where(r => r.Roles.Contains(user.Role)).ToList();
        int n = 0;
        foreach (var section in allowed.Select(r => r.Section).Distinct())
        {
            var title = new TextBlock
            {
                Text = section.ToUpperInvariant(), Foreground = (System.Windows.Media.Brush)FindResource("TextMuted"),
                FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(22, 16, 0, 4),
            };
            var line = new Border { Height = 1, Background = (System.Windows.Media.Brush)FindResource("SidebarHover"), Margin = new Thickness(18, 10, 18, 6), Visibility = Visibility.Collapsed };
            _sections.Add((title, line));
            Nav.Children.Add(title); Nav.Children.Add(line);
            foreach (var r in allowed.Where(x => x.Section == section))
            {
                n++;
                var label = new TextBlock { Text = r.Label, Margin = new Thickness(8, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
                _navLabels.Add(label);
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(new TextBlock { Text = r.Icon, FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 16, Width = 24, TextAlignment = TextAlignment.Center });
                content.Children.Add(label);
                var b = new Button { Content = content, Style = (Style)FindResource("NavButton"), ToolTip = n <= 9 ? $"{r.Label}  (Ctrl+{n})" : r.Label };
                b.Click += (_, _) => Navigate(r.Id);
                _buttons[r.Id] = b;
                Nav.Children.Add(b);
                if (n <= 9)
                {
                    var id = r.Id;
                    InputBindings.Add(new System.Windows.Input.KeyBinding(new RelayCommand(() => Navigate(id)), (System.Windows.Input.Key)((int)System.Windows.Input.Key.D1 + n - 1), System.Windows.Input.ModifierKeys.Control));
                }
            }
        }
        InputBindings.Add(new System.Windows.Input.KeyBinding(new RelayCommand(() => SetCollapsed(!_collapsed)), System.Windows.Input.Key.B, System.Windows.Input.ModifierKeys.Control));
        Navigate(allowed[0].Id);

        _clock.Tick += (_, _) => UpdateCashBadge();
        _clock.Start();
        UpdateCashBadge();
    }

    public void Navigate(string id)
    {
        var route = _routes.First(r => r.Id == id);
        foreach (var (key, button) in _buttons) button.Tag = key == id ? "active" : null;
        PageTitle.Text = route.Label;
        Host.Content = route.Create();
        UpdateCashBadge();
    }

    public void UpdateCashBadge()
    {
        if (App.User.Role == Roles.Tecnico) { CashBadge.Text = ""; return; }
        var open = App.S.CashSessions.IsOpen();
        CashBadge.Text = open ? "● Caixa aberto" : "● Caixa fechado";
        CashBadge.Foreground = (System.Windows.Media.Brush)FindResource(open ? "Success" : "TextMuted");
    }

    sealed class RelayCommand : System.Windows.Input.ICommand
    {
        readonly Action _run;
        public RelayCommand(Action run) => _run = run;
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _run();
    }

    void Collapse_Click(object sender, RoutedEventArgs e) => SetCollapsed(!_collapsed);

    /// <summary>Menu recolhido: só ícones (68 px); expandido: ícones + rótulos (248 px).</summary>
    void SetCollapsed(bool collapsed)
    {
        _collapsed = collapsed;
        SidebarCol.Width = new GridLength(collapsed ? 68 : 248);
        var vis = collapsed ? Visibility.Collapsed : Visibility.Visible;
        Brand.Visibility = BrandLogo.Visibility = UserInfo.Visibility = PwdLabel.Visibility = LogoutLabel.Visibility = vis;
        foreach (var l in _navLabels) l.Visibility = vis;
        foreach (var (title, line) in _sections)
        {
            title.Visibility = vis;
            line.Visibility = collapsed ? Visibility.Visible : Visibility.Collapsed;
        }
        CollapseBtn.Visibility = Visibility.Visible;
    }

    void ShowAvatar()
    {
        var img = Avatar.ToImage(App.User.Avatar);
        AvatarBox.Background = img is null ? (System.Windows.Media.Brush)FindResource("Primary") : new System.Windows.Media.ImageBrush(img) { Stretch = System.Windows.Media.Stretch.UniformToFill };
        UserInitials.Visibility = img is null ? Visibility.Visible : Visibility.Collapsed;
    }

    void Avatar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Escolher sua foto", Filter = "Imagens (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var png = Avatar.FromFile(dlg.FileName);
            App.S.Auth.SetAvatar(App.User.Id, png);
            App.User.Avatar = png;
            ShowAvatar();
        }
        catch (Exception ex) { Ui.Error(ex.Message); }
    }

    void AvatarRemove_Click(object sender, RoutedEventArgs e)
    {
        if (!Ui.Try(() => App.S.Auth.SetAvatar(App.User.Id, null))) return;
        App.User.Avatar = null;
        ShowAvatar();
    }

    void ChangePassword_Click(object sender, RoutedEventArgs e) => LoginWindow.ChangePassword(this, App.User.Id, forced: false);

    void Logout_Click(object sender, RoutedEventArgs e)
    {
        _clock.Stop();
        new LoginWindow().Show();
        Close();
    }
}
