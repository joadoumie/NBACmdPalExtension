// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using NBAExtension.Pages;
using NBAExtension.Helpers;
using NBAExtension.Settings;

namespace NBAExtension;

public partial class NBAExtensionCommandsProvider : CommandProvider
{
    private readonly SettingsManager _settings = new();
    private readonly StoreUpdateChecker _updates = new();
    private readonly ICommandItem[] _commands;

    // Return more commands like GH links etc. 
    private static IContextItem[] GetAboutContextItems()
    {
        return [
            new CommandContextItem(new OpenUrlCommand("https://github.com/joadoumie/NBACmdPalExtension/issues/new?template=feature_request.yml") { Name = "Request New Feature", Result = CommandResult.Dismiss() }) { Icon = new IconInfo("\uD83C\uDFC0") },
            new CommandContextItem(new OpenUrlCommand("https://github.com/joadoumie/NBACmdPalExtension/issues/new?template=bug_report.yml") { Name = "Report a Bug", Result = CommandResult.Dismiss() }) { Icon = new IconInfo("\uD83D\uDC1B") },
            new CommandContextItem(new OpenUrlCommand("https://github.com/joadoumie/NBACmdPalExtension") { Name = "View Source Code", Result = CommandResult.Dismiss() }) { Icon = new IconInfo("\u2328\uFE0F") },
        ];
    }

    public NBAExtensionCommandsProvider()
    {
        DisplayName = "NBA Command Palette Extension";
        Icon = IconHelpers.FromRelativePath("Assets\\StoreLogo.png");
        Settings = new CommandOrderSettingsPage(_settings);
        _commands = [
            new CommandItem(new ViewGamesDynamicPage(_settings, _updates)) { Title = "View NBA Games", Icon = NbaIcons.LeagueLogo, MoreCommands = GetAboutContextItems() },
            new CommandItem(new ViewStandingsDynamicPage(_settings, _updates)) { Title = "View NBA Standings", Icon = NbaIcons.LeagueLogo, MoreCommands = GetAboutContextItems() },
        ];

        // Once the Store reports an update, list it first among the extension's commands.
        _updates.UpdateFound += (_, _) => RaiseItemsChanged();
        _updates.CheckIfDue();
    }

    public override ICommandItem[] TopLevelCommands()
    {
        _updates.CheckIfDue();
        if (_updates.UpdateItem is { } updateItem)
        {
            return [updateItem, .. _commands];
        }

        return _commands;
    }

}
