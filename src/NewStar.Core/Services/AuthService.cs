using NewStar.Core.Data;
using NewStar.Core.Models;

namespace NewStar.Core.Services;

public class AuthService
{
    public const string DefaultAdminEmail = "admin@eletronicanewstar.com.br";
    public const string DefaultAdminPassword = "admin123";

    readonly Database _db;
    public AuthService(Database db) { _db = db; }

    const string UserSelect = "SELECT u.*, (SELECT t.id FROM technicians t WHERE t.user_id = u.id) AS technician_id FROM users u";

    /// <summary>Primeira execução: cria o administrador (troca de senha obrigatória no primeiro acesso).</summary>
    public void EnsureSeed()
    {
        _db.Run(u =>
        {
            if (u.Scalar<long>("SELECT COUNT(*) FROM users") == 0)
            {
                u.Exec(
                    "INSERT INTO users (name, email, password_hash, role, active, must_change_password) VALUES (@n,@e,@h,'admin',1,1)",
                    new { n = "Administrador", e = DefaultAdminEmail, h = BCrypt.Net.BCrypt.HashPassword(DefaultAdminPassword, 10) });
            }
        });
    }

    public User Login(string email, string password)
    {
        var user = _db.Run(u => u.First<User>($"{UserSelect} WHERE u.email = @e", new { e = (email ?? "").Trim() }));
        if (user is null || !user.Active || !BCrypt.Net.BCrypt.Verify(password ?? "", user.PasswordHash))
            throw new AppException("E-mail ou senha inválidos.");
        return user;
    }

    public void ChangePassword(long userId, string newPassword)
    {
        CheckPassword(newPassword);
        _db.Run(u => u.Exec(
            "UPDATE users SET password_hash=@h, must_change_password=0, updated_at=datetime('now','localtime') WHERE id=@id",
            new { h = BCrypt.Net.BCrypt.HashPassword(newPassword, 10), id = userId }));
    }

    /// <summary>Define (ou remove, com null) a foto de perfil do usuário.</summary>
    public void SetAvatar(long userId, byte[]? png) =>
        _db.Run(u => u.Exec("UPDATE users SET avatar=@a, updated_at=datetime('now','localtime') WHERE id=@id", new { a = png, id = userId }));

    static void CheckPassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 6) throw new AppException("A senha deve ter no mínimo 6 caracteres.");
        if (password == DefaultAdminPassword || password == "123456") throw new AppException("Escolha uma senha diferente da padrão.");
    }

    public List<User> List() => _db.Run(u => u.Query<User>($"{UserSelect} ORDER BY u.name"));

    public User Get(long id) => _db.Run(u => u.First<User>($"{UserSelect} WHERE u.id=@id", new { id })) ?? throw new AppException("Usuário não encontrado.");

    /// <summary>Cria ou atualiza. Senha obrigatória só na criação. Usuário "tecnico" ganha o cadastro de técnico junto.</summary>
    public User Save(User user, string? password, string? specialty = null, string? phone = null)
    {
        Validate.Required(user.Name, "Nome é obrigatório.");
        Validate.Required(user.Email, "E-mail é obrigatório.");
        Validate.Email(user.Email);
        if (!Roles.All.Contains(user.Role)) throw new AppException("Perfil inválido.");
        var cleanPhone = Validate.Phone(phone, false);

        return _db.Run(u =>
        {
            var emailInUse = u.First<long?>("SELECT id FROM users WHERE email=@e AND id<>@id", new { e = user.Email.Trim(), id = user.Id });
            if (emailInUse is not null) throw new AppException("Já existe um usuário cadastrado com este e-mail.");

            if (user.Id == 0)
            {
                if (string.IsNullOrEmpty(password)) throw new AppException("Informe a senha do novo usuário.");
                CheckPassword(password);
                user.Id = u.Insert(
                    "INSERT INTO users (name,email,password_hash,role,active,must_change_password) VALUES (@Name,@Email,@h,@Role,@Active,1)",
                    new { user.Name, Email = user.Email.Trim(), h = BCrypt.Net.BCrypt.HashPassword(password, 10), user.Role, user.Active });
            }
            else
            {
                var existing = u.First<User>("SELECT * FROM users WHERE id=@id", new { id = user.Id }) ?? throw new AppException("Usuário não encontrado.");
                var losesAdmin = existing.Role == Roles.Admin && existing.Active && (user.Role != Roles.Admin || !user.Active);
                if (losesAdmin && u.Scalar<long>("SELECT COUNT(*) FROM users WHERE role='admin' AND active=1 AND id<>@id", new { id = user.Id }) == 0)
                    throw new AppException("Precisa existir pelo menos um administrador ativo.");

                u.Exec("UPDATE users SET name=@Name,email=@Email,role=@Role,active=@Active,updated_at=datetime('now','localtime') WHERE id=@Id",
                    new { user.Name, Email = user.Email.Trim(), user.Role, user.Active, user.Id });
                if (!string.IsNullOrEmpty(password))
                {
                    CheckPassword(password);
                    u.Exec("UPDATE users SET password_hash=@h, must_change_password=1 WHERE id=@id",
                        new { h = BCrypt.Net.BCrypt.HashPassword(password, 10), id = user.Id });
                }
            }

            if (user.Role == Roles.Tecnico)
            {
                var techId = u.First<long?>("SELECT id FROM technicians WHERE user_id=@id", new { id = user.Id });
                if (techId is null)
                    u.Exec("INSERT INTO technicians (user_id,name,email,phone,specialty,active) VALUES (@id,@Name,@Email,@phone,@spec,@Active)",
                        new { id = user.Id, user.Name, Email = user.Email.Trim(), phone = cleanPhone, spec = specialty ?? "Geral", user.Active });
                else
                    u.Exec("UPDATE technicians SET name=@Name, email=@Email, active=@Active WHERE id=@t", new { user.Name, Email = user.Email.Trim(), user.Active, t = techId });
            }
            return u.First<User>($"{UserSelect} WHERE u.id=@id", new { id = user.Id })!;
        });
    }
}
