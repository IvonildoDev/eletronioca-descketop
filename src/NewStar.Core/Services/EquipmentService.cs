using Microsoft.Data.Sqlite;
using NewStar.Core.Data;
using NewStar.Core.Models;

namespace NewStar.Core.Services;

public class EquipmentService
{
    readonly Database _db;
    readonly AppPaths _paths;
    public EquipmentService(Database db, AppPaths paths) { _db = db; _paths = paths; }

    const string Select = "SELECT e.*, c.name AS customer_name FROM equipments e JOIN customers c ON c.id = e.customer_id";

    public List<Equipment> List(string? search = null, long? customerId = null, string? category = null, int limit = 500) => _db.Run(u =>
    {
        var like = $"%{search?.Trim()}%";
        return u.Query<Equipment>(
            $@"{Select}
               WHERE (@s = '' OR e.brand LIKE @like OR e.model LIKE @like OR e.serial_number LIKE @like OR e.barcode LIKE @like OR c.name LIKE @like)
                 AND (@cust IS NULL OR e.customer_id=@cust) AND (@cat IS NULL OR e.category=@cat)
               ORDER BY e.created_at DESC LIMIT @limit",
            new { s = search?.Trim() ?? "", like, cust = customerId, cat = category, limit });
    });

    public Equipment Get(long id) => _db.Run(u => u.First<Equipment>($"{Select} WHERE e.id=@id", new { id })) ?? throw new AppException("Equipamento não encontrado.");

    public Equipment Save(Equipment e)
    {
        if (e.CustomerId <= 0) throw new AppException("Selecione o cliente.");
        if (!Lists.Categories.Contains(e.Category)) throw new AppException("Categoria inválida.");
        Validate.Required(e.Brand, "Marca é obrigatória.");
        Validate.Required(e.Model, "Modelo é obrigatório.");
        Validate.Required(e.ReportedDefect, "Descreva o defeito relatado.");
        if (string.IsNullOrWhiteSpace(e.Subtype)) e.Subtype = "Outro";
        e.Voltage = string.IsNullOrWhiteSpace(e.Voltage) ? "Bivolt" : e.Voltage;
        e.SerialNumber = Validate.Empty(e.SerialNumber);
        e.Barcode = Validate.Empty(e.Barcode);

        return _db.Run(u =>
        {
            if (u.Scalar<long>("SELECT COUNT(*) FROM customers WHERE id=@id", new { id = e.CustomerId }) == 0)
                throw new AppException("Cliente vinculado não encontrado.");
            if (e.Id == 0)
                e.Id = u.Insert(
                    @"INSERT INTO equipments (customer_id,category,subtype,brand,model,serial_number,barcode,voltage,reported_defect,accessories,entry_condition,notes)
                      VALUES (@CustomerId,@Category,@Subtype,@Brand,@Model,@SerialNumber,@Barcode,@Voltage,@ReportedDefect,@Accessories,@EntryCondition,@Notes)", e);
            else if (u.Exec(
                @"UPDATE equipments SET customer_id=@CustomerId,category=@Category,subtype=@Subtype,brand=@Brand,model=@Model,serial_number=@SerialNumber,barcode=@Barcode,
                    voltage=@Voltage,reported_defect=@ReportedDefect,accessories=@Accessories,entry_condition=@EntryCondition,notes=@Notes,
                    updated_at=datetime('now','localtime') WHERE id=@Id", e) == 0)
                throw new AppException("Equipamento não encontrado.");
            return u.First<Equipment>($"{Select} WHERE e.id=@id", new { id = e.Id })!;
        });
    }

    public void Delete(long id)
    {
        List<string> files;
        try
        {
            files = _db.Run(u =>
            {
                var paths = u.Query<string>("SELECT file_path FROM equipment_photos WHERE equipment_id=@id", new { id });
                u.Exec("DELETE FROM equipments WHERE id=@id", new { id });
                return paths;
            });
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new AppException("Este equipamento tem ordens de serviço e não pode ser excluído.");
        }
        foreach (var f in files) TryDelete(f);
    }

    // ---------- Fotos ----------
    public List<EquipmentPhoto> Photos(long equipmentId) => _db.Run(u =>
        u.Query<EquipmentPhoto>("SELECT * FROM equipment_photos WHERE equipment_id=@equipmentId ORDER BY photo_type, created_at DESC", new { equipmentId }));

    public string PhotoFullPath(EquipmentPhoto photo) => Path.Combine(_paths.PhotosDir, photo.FilePath);

    const long MaxPhotoBytes = 10 * 1024 * 1024;

    public List<EquipmentPhoto> AddPhotos(long equipmentId, IEnumerable<string> sourceFiles, string photoType, long? serviceOrderId, string? caption, long userId)
    {
        var files = sourceFiles.ToList();
        if (files.Count == 0) throw new AppException("Nenhuma foto selecionada.");
        if (photoType is not ("entrada" or "saida")) photoType = "entrada";
        foreach (var f in files)
        {
            if (!File.Exists(f)) throw new AppException($"Arquivo não encontrado: {f}");
            if (new FileInfo(f).Length > MaxPhotoBytes) throw new AppException($"A foto {Path.GetFileName(f)} passa de 10 MB.");
            if (!IsImage(f)) throw new AppException($"{Path.GetFileName(f)} não é uma foto JPG, PNG ou WEBP.");
        }

        var copied = new List<(string Original, string Stored)>();
        try
        {
            foreach (var f in files)
            {
                var stored = $"{Guid.NewGuid():N}{Path.GetExtension(f).ToLowerInvariant()}";
                File.Copy(f, Path.Combine(_paths.PhotosDir, stored));
                copied.Add((Path.GetFileName(f), stored));
            }
            return _db.Run(u =>
            {
                if (u.Scalar<long>("SELECT COUNT(*) FROM equipments WHERE id=@equipmentId", new { equipmentId }) == 0)
                    throw new AppException("Equipamento não encontrado.");
                var saved = new List<EquipmentPhoto>();
                foreach (var (original, stored) in copied)
                {
                    var id = u.Insert(
                        "INSERT INTO equipment_photos (equipment_id,service_order_id,photo_type,file_name,file_path,caption,uploaded_by) VALUES (@equipmentId,@serviceOrderId,@photoType,@original,@stored,@caption,@userId)",
                        new { equipmentId, serviceOrderId, photoType, original, stored, caption = Validate.Empty(caption), userId });
                    saved.Add(u.First<EquipmentPhoto>("SELECT * FROM equipment_photos WHERE id=@id", new { id })!);
                }
                return saved;
            });
        }
        catch
        {
            foreach (var (_, stored) in copied) TryDelete(stored);
            throw;
        }
    }

    public void DeletePhoto(long photoId)
    {
        var path = _db.Run(u =>
        {
            var p = u.First<string>("SELECT file_path FROM equipment_photos WHERE id=@photoId", new { photoId }) ?? throw new AppException("Foto não encontrada.");
            u.Exec("DELETE FROM equipment_photos WHERE id=@photoId", new { photoId });
            return p;
        });
        TryDelete(path);
    }

    void TryDelete(string storedName)
    {
        try { File.Delete(Path.Combine(_paths.PhotosDir, Path.GetFileName(storedName))); } catch (IOException) { }
    }

    /// <summary>Confere os primeiros bytes: JPG, PNG ou WEBP de verdade (a extensão não basta).</summary>
    public static bool IsImage(string path)
    {
        var head = new byte[12];
        using (var fs = File.OpenRead(path)) { if (fs.Read(head, 0, 12) < 12) return false; }
        var jpg = head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF;
        var png = head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47 && head[4] == 0x0D && head[5] == 0x0A && head[6] == 0x1A && head[7] == 0x0A;
        var webp = System.Text.Encoding.ASCII.GetString(head, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(head, 8, 4) == "WEBP";
        return jpg || png || webp;
    }
}
