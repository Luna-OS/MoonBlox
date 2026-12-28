using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Voidstrap.Integrations.Plugins;
using Voidstrap.Resources;
using Voidstrap.UI;
using Wpf.Ui.Common;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class VoidstrapModsPage
{
    private void RenderMoonMods()
    {
        string query = LibraryQuery().Trim();
        List<MoonMods.MoonMod> mods = MoonMods.All.Where(mod => mod.Matches(query)).ToList();
        IReadOnlyList<PluginHost.ModInfo> installed = PluginHost.ListMods();
        MoonModsSection.Visibility = mods.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        MoonModsHost.Items.Clear();
        foreach (MoonMods.MoonMod mod in mods)
            MoonModsHost.Items.Add(BuildMoonModCard(mod, installed.FirstOrDefault(info => info.Name == mod.Name)));
    }

    private Border BuildMoonModCard(MoonMods.MoonMod mod, PluginHost.ModInfo? installed)
    {
        Grid row = new();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Border icon = new() { Child = MakeModSymbol(mod.Icon) };
        icon.SetResourceReference(StyleProperty, "RowIcon");
        row.Children.Add(icon);

        StackPanel text = new() { Margin = new Thickness(16, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(text, 1);
        text.Children.Add(StyledText("RowTitle", mod.Title));
        text.Children.Add(StyledText("RowSummary", mod.Description));
        TextBlock network = StyledText(
            "RowMeta",
            mod.Network.Count == 0
                ? Strings.Ui_VoidstrapMods_LibraryNoNetwork
                : string.Format(Strings.Ui_VoidstrapMods_LibraryNetwork, string.Join(", ", mod.Network))
        );
        network.Margin = new Thickness(0, 10, 0, 0);
        text.Children.Add(network);
        row.Children.Add(text);

        StackPanel buttons = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(buttons, 2);
        ModLibrary.InstallState state = MoonMods.GetState(mod);
        if (state is ModLibrary.InstallState.Installed or ModLibrary.InstallState.UpdateAvailable && installed is { Loaded: true })
        {
            Wpf.Ui.Controls.Button open = new()
            {
                Content = Strings.Common_Open,
                Icon = SymbolRegular.Open24,
                Appearance = ControlAppearance.Primary,
                Margin = new Thickness(0, 0, 8, 0),
                Tag = mod,
            };
            open.Click += MoonModOpen_Click;
            buttons.Children.Add(open);
        }
        if (state == ModLibrary.InstallState.Installed)
        {
            bool on = installed?.Consent == "on";
            Wpf.Ui.Controls.Button toggle = new()
            {
                MinWidth = 84,
                Appearance = on ? ControlAppearance.Secondary : ControlAppearance.Primary,
                Content = on ? Strings.Ui_VoidstrapMods_LibraryDisable : Strings.Ui_VoidstrapMods_LibraryEnable,
                Icon = on ? SymbolRegular.Pause24 : SymbolRegular.Play24,
                Tag = mod.Name,
            };
            toggle.Click += CreateModToggle_Click;
            buttons.Children.Add(toggle);
        }
        else
        {
            Wpf.Ui.Controls.Button install = new() { MinWidth = 84, Tag = mod };
            ApplyInstallState(install, state);
            install.Click += MoonModInstall_Click;
            buttons.Children.Add(install);
        }
        row.Children.Add(buttons);

        Border card = new() { Child = row };
        card.SetResourceReference(StyleProperty, "RowCard");
        return card;
    }

    private void MoonModOpen_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: MoonMods.MoonMod mod } && Window.GetWindow(this) is MainWindow window)
            window.NavigateFromPlugin("mod:" + mod.Name + ":" + MoonMods.PageId);
    }

    private async void MoonModInstall_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Wpf.Ui.Controls.Button { Tag: MoonMods.MoonMod mod } button)
            return;
        if (
            MoonMods.GetState(mod) == ModLibrary.InstallState.UpdateAvailable
            && Frontend.ShowMessageBox(
                string.Format(Strings.Ui_VoidstrapMods_MoonModUpdatePrompt, mod.Title),
                MessageBoxImage.Question,
                MessageBoxButton.YesNo,
                MessageBoxResult.No
            ) != MessageBoxResult.Yes
        )
            return;
        button.IsEnabled = false;
        bool wasInstalled = MoonMods.GetState(mod) != ModLibrary.InstallState.NotInstalled;
        try
        {
            await Task.Run(() => MoonMods.Install(mod));
            if (!wasInstalled)
                PluginHost.SetEnabled(mod.Name, true, reload: false);
            await Task.Run(PluginHost.Reload);
        }
        catch (Exception ex)
        {
            Frontend.ShowMessageBox(string.Format(Strings.Ui_VoidstrapMods_LibraryInstallFailed, mod.Title, ex.Message), MessageBoxImage.Error);
        }
        RenderMods();
        RenderMoonMods();
    }
}
