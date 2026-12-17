using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using ASTStudio.Models;

namespace ASTStudio.Controls;

public sealed class PaletteCommandItem
{
    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Keywords { get; init; } = string.Empty;
    public Action Execute { get; init; } = () => { };
}

public partial class CommandPaletteWindow : Window
{
    private readonly List<PaletteCommandItem> _allCommands;

    public CommandPaletteWindow(List<PaletteCommandItem> commands)
    {
        InitializeComponent();
        _allCommands = commands;

        HintText.Text = StudioLocalization.Pick(
            "Setas \u2191\u2193 para escolher  \u2022  Enter para abrir/executar  \u2022  Esc para fechar",
            "Up/Down arrows to select  \u2022  Enter to run  \u2022  Esc to close");

        Loaded += (_, _) =>
        {
            ApplyFilter(string.Empty);
            SearchBox.Focus();
        };
    }

    private void SearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        => ApplyFilter(SearchBox.Text);

    private void ApplyFilter(string query)
    {
        string q = (query ?? string.Empty).Trim();
        IEnumerable<PaletteCommandItem> filtered = string.IsNullOrEmpty(q)
            ? _allCommands
            : _allCommands.Where(c =>
                c.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Subtitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Category.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Keywords.Contains(q, StringComparison.OrdinalIgnoreCase));

        var list = filtered.ToList();
        ResultsList.ItemsSource = list;
        if (list.Count > 0) ResultsList.SelectedIndex = 0;
    }

    private void RunSelected()
    {
        if (ResultsList.SelectedItem is PaletteCommandItem item)
        {
            Close();
            item.Execute();
        }
    }

    private void ResultsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => RunSelected();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            RunSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && ResultsList.Items.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Min(ResultsList.Items.Count - 1, ResultsList.SelectedIndex + 1);
            ResultsList.ScrollIntoView(ResultsList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && ResultsList.Items.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Max(0, ResultsList.SelectedIndex - 1);
            ResultsList.ScrollIntoView(ResultsList.SelectedItem);
            e.Handled = true;
        }
    }
}
