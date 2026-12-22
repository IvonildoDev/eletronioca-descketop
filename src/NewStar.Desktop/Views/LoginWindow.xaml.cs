using System.Windows;
using NewStar.Core.Services;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        // Enquanto a senha padrão do administrador não foi trocada, mostra a dica de primeiro acesso
        var firstRun = App.S.Auth.List().Any(u => u.Email == AuthService.DefaultAdminEmail && u.MustChangePassword);
        if (firstRun)
        {
            EmailBox.Text = AuthService.DefaultAdminEmail;
            FirstRunHint.Text = $"Primeiro acesso: entre com a senha \"{AuthService.DefaultAdminPassword}\". O sistema pedirá para você criar uma senha nova.";
        }
        Loaded += (_, _) => (string.IsNullOrEmpty(EmailBox.Text) ? (UIElement)EmailBox : PasswordBox).Focus();
    }

    void Login_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        try
        {
            var user = App.S.Auth.Login(EmailBox.Text, PasswordBox.Password);
            if (user.MustChangePassword)
            {
                if (!ChangePassword(this, user.Id, forced: true)) return;
                user = App.S.Auth.Get(user.Id);
            }
            App.User = user;
            new MainWindow().Show();
            Close();
        }
        catch (AppException ex) { ErrorText.Text = ex.Message; PasswordBox.Clear(); PasswordBox.Focus(); }
    }

    /// <summary>Pede a senha nova duas vezes. Devolve true se foi trocada.</summary>
    public static bool ChangePassword(Window owner, long userId, bool forced)
    {
        var form = new FormDialog(forced ? "Crie sua senha" : "Alterar senha", 420, "Salvar senha")
            .Note(forced ? "Por segurança, escolha uma senha pessoal antes de continuar (mínimo 6 caracteres)." : "Mínimo 6 caracteres.")
            .Password("p1", "Nova senha", 2).Password("p2", "Repita a nova senha", 2);
        form.Owner = owner;
        form.Submit = () =>
        {
            if (form.Str("p1") != form.Str("p2")) throw new AppException("As senhas não conferem.");
            App.S.Auth.ChangePassword(userId, form.Str("p1") ?? "");
        };
        return form.ShowDialog() == true;
    }
}
