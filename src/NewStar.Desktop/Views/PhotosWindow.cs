using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using NewStar.Core.Models;
using NewStar.Desktop.Infra;

namespace NewStar.Desktop.Views;

/// <summary>Fotos de entrada e saída de um equipamento: adicionar, ampliar (duplo clique) e excluir.</summary>
public sealed class PhotosWindow : Window
{
    readonly long _equipmentId;
    readonly long? _orderId;
    readonly WrapPanel _panel = new();
    EquipmentPhoto? _selected;
    Border? _selectedBorder;
    readonly Button _delete = new() { Content = "Excluir selecionada", IsEnabled = false };

    public PhotosWindow(long equipmentId, string title, long? serviceOrderId = null)
    {
        _equipmentId = equipmentId; _orderId = serviceOrderId;
        Title = $"Fotos — {title}";
        Width = 820; Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Ui.OwnerFor(this);

        var add1 = new Button { Content = "Adicionar fotos de ENTRADA", Style = (Style)FindResource("PrimaryButton") };
        var add2 = new Button { Content = "Adicionar fotos de SAÍDA" };
        add1.Click += (_, _) => Add("entrada");
        add2.Click += (_, _) => Add("saida");
        _delete.Click += (_, _) => Delete();
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        bar.Children.Add(add1); bar.Children.Add(add2); bar.Children.Add(_delete);
        var hint = new TextBlock { Text = "Duplo clique em uma foto para ampliar. Aceita JPG, PNG e WEBP de até 10 MB.", Style = (Style)FindResource("Hint") };
        DockPanel.SetDock(bar, Dock.Top);
        DockPanel.SetDock(hint, Dock.Bottom);
        Content = new DockPanel
        {
            Margin = new Thickness(16),
            Children = { bar, hint, new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } },
        };
        Loaded += (_, _) => Reload();
    }

    void Reload()
    {
        _panel.Children.Clear();
        _selected = null; _selectedBorder = null; _delete.IsEnabled = false;
        var photos = new List<EquipmentPhoto>();
        if (!Ui.Try(() => photos = App.S.Equipments.Photos(_equipmentId))) return;
        if (photos.Count == 0) _panel.Children.Add(new TextBlock { Text = "Nenhuma foto cadastrada.", Style = (Style)FindResource("Hint"), Margin = new Thickness(4) });
        foreach (var p in photos)
        {
            var full = App.S.Equipments.PhotoFullPath(p);
            var img = new Image { Source = Ui.LoadImage(full, 220), Width = 180, Height = 135, Stretch = Stretch.UniformToFill };
            var label = new TextBlock
            {
                Text = $"{(p.PhotoType == "entrada" ? "Entrada" : "Saída")} • {p.CreatedAt:dd/MM/yyyy}{(string.IsNullOrWhiteSpace(p.Caption) ? "" : " • " + p.Caption)}",
                FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4, 0, 0), MaxWidth = 180,
            };
            var border = new Border
            {
                Child = new StackPanel { Children = { new Border { Child = img, ClipToBounds = true, CornerRadius = new CornerRadius(6) }, label } },
                Margin = new Thickness(6), Padding = new Thickness(6), BorderThickness = new Thickness(2),
                BorderBrush = Brushes.Transparent, CornerRadius = new CornerRadius(8), Background = Brushes.White, Cursor = Cursors.Hand,
            };
            border.MouseLeftButtonDown += (_, e) =>
            {
                if (_selectedBorder is not null) _selectedBorder.BorderBrush = Brushes.Transparent;
                _selected = p; _selectedBorder = border; border.BorderBrush = (Brush)FindResource("Primary"); _delete.IsEnabled = true;
                if (e.ClickCount == 2) Process.Start(new ProcessStartInfo(full) { UseShellExecute = true });
            };
            _panel.Children.Add(border);
        }
    }

    void Add(string type)
    {
        var dlg = new OpenFileDialog { Title = "Escolher fotos", Multiselect = true, Filter = "Imagens (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp" };
        if (dlg.ShowDialog(this) != true) return;
        if (Ui.Try(() => App.S.Equipments.AddPhotos(_equipmentId, dlg.FileNames, type, _orderId, null, App.User.Id))) Reload();
    }

    void Delete()
    {
        if (_selected is null || !Ui.Confirm("Excluir esta foto definitivamente?")) return;
        if (Ui.Try(() => App.S.Equipments.DeletePhoto(_selected.Id))) Reload();
    }
}
