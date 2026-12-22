using NewStar.Core.Models;
using NewStar.Core.Services;

namespace NewStar.Tests;

public class ListGetTests
{
    [Fact]
    public void Lista_devolve_ids_que_o_Get_encontra()
    {
        var dir = Path.Combine(Path.GetTempPath(), "newstar-lg-" + Guid.NewGuid().ToString("N"));
        var s = new AppServices(new AppPaths(dir));
        var admin = s.Auth.Login(AuthService.DefaultAdminEmail, AuthService.DefaultAdminPassword).Id;
        var c = s.Customers.Save(new Customer { Name = "A", Phone = "11987654321" });
        var e = s.Equipments.Save(new Equipment { CustomerId = c.Id, Brand = "x", Model = "y", ReportedDefect = "z" });
        var tech = s.Auth.Save(new User { Name = "T", Email = "t@x.com", Role = Roles.Tecnico }, "abc123");
        var techId = s.Technicians.List().First().Id;
        s.Orders.Create(new NewServiceOrder { CustomerId = c.Id, EquipmentId = e.Id, TechnicianId = techId, ReportedDefect = "w" }, admin);
        var listed = s.Orders.List().First();
        Assert.True(listed.Id > 0, $"Id={listed.Id}");
        Assert.Equal(listed.Id, s.Orders.Get(listed.Id).Id);
    }
}
