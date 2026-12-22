using System.Text.RegularExpressions;

namespace NewStar.Core.Services;

/// <summary>Erro de regra de negócio, com mensagem pronta para mostrar ao usuário.</summary>
public class AppException : Exception
{
    public AppException(string message) : base(message) { }
}

public static class Money
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    public static string Format(decimal value) => value.ToString("C2", new System.Globalization.CultureInfo("pt-BR"));
}

public static class Validate
{
    public static string Digits(string? value) => Regex.Replace(value ?? "", @"\D", "");

    /// <summary>Aceita com ou sem máscara e devolve (11) 98765-4321. Exige DDD + 9 dígitos.</summary>
    public static string? Phone(string? value, bool required, string label = "Telefone")
    {
        var digits = Digits(value);
        if (digits.Length == 0)
        {
            if (required) throw new AppException($"{label} é obrigatório.");
            return null;
        }
        if (digits.Length != 11) throw new AppException($"{label} deve ter DDD + 9 dígitos (11 no total).");
        return $"({digits[..2]}) {digits.Substring(2, 5)}-{digits[7..]}";
    }

    public static string? Empty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static void Required(string? value, string message)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new AppException(message);
    }

    public static void Email(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        if (!Regex.IsMatch(value.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) throw new AppException("E-mail inválido.");
    }
}

public sealed class AppPaths
{
    public AppPaths(string root)
    {
        Root = root;
        Directory.CreateDirectory(root);
        PhotosDir = Path.Combine(root, "fotos");
        BackupDir = Path.Combine(root, "backups");
        Directory.CreateDirectory(PhotosDir);
        Directory.CreateDirectory(BackupDir);
    }
    public string Root { get; }
    public string PhotosDir { get; }
    public string BackupDir { get; }
    public string DatabaseFile => Path.Combine(Root, "eletronica.db");

    public static AppPaths Default() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EletronicaNewStar"));
}
