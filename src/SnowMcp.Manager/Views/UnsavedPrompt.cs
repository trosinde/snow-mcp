using System.Windows;
using System.Windows.Controls;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Manager.Views;

/// <summary>"Save changes to the permissions?" with Save / Discard / Cancel (spec catalog-permissions-page); false means stay.</summary>
public static class UnsavedPrompt
{
    private enum Choice
    {
        Cancel,
        Save,
        Discard,
    }

    public static bool Resolve(Window owner, CatalogPageViewModel page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (!page.HasChanges)
        {
            return true;
        }

        switch (Ask(owner))
        {
            case Choice.Save:
                page.Save();
                return true;
            case Choice.Discard:
                _ = page.LoadAsync();
                return true;
            default:
                return false;
        }
    }

    private static Choice Ask(Window owner)
    {
        var choice = Choice.Cancel;
        var dialog = new Window
        {
            Owner = owner,
            Title = "Snow MCP Manager",
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            FontFamily = (System.Windows.Media.FontFamily)Application.Current.FindResource("UiFont"),
        };

        Button Make(string text, Choice value, string style, bool isDefault = false, bool isCancel = false)
        {
            var b = new Button
            {
                Content = text,
                Margin = new Thickness(8, 0, 0, 0),
                IsDefault = isDefault,
                IsCancel = isCancel,
                Style = (Style)Application.Current.FindResource(style),
            };
            b.Click += (_, _) =>
            {
                choice = value;
                dialog.Close();
            };
            return b;
        }

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        buttons.Children.Add(Make("Save", Choice.Save, "BtnPrimary", isDefault: true));
        buttons.Children.Add(Make("Discard", Choice.Discard, "Btn"));
        buttons.Children.Add(Make("Cancel", Choice.Cancel, "Btn", isCancel: true));
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = CatalogPageViewModel.SavePrompt, FontSize = 15, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(buttons);
        dialog.Content = panel;
        dialog.ShowDialog();
        return choice;
    }
}
