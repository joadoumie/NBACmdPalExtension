// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.ApplicationModel;
using Windows.Services.Store;

namespace NBAExtension.Helpers;

/// <summary>A newer version of the extension waiting in the Microsoft Store.</summary>
/// <param name="Version">The new version, or null if the Store didn't say.</param>
/// <param name="Mandatory">True if the update was marked mandatory in Partner Center.</param>
internal sealed record StoreUpdateInfo(string? Version, bool Mandatory);

/// <summary>
/// Asks the Microsoft Store whether a newer version of the extension is available, so the
/// palette can point people at it. The Store auto-updates apps on its own schedule (and not
/// at all for people who turned that off); this only makes a waiting update visible.
/// </summary>
internal sealed class StoreUpdateChecker
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    private readonly object _lock = new();
    private DateTime _lastCheck = DateTime.MinValue;
    private bool _checking;
    private volatile StoreUpdateInfo? _available;
    private ListItem? _updateItem;

    /// <summary>Raised (on a background thread) when an update is first found.</summary>
    public event EventHandler? UpdateFound;

    /// <summary>Gets the waiting update, or null if there isn't one (or we couldn't tell).</summary>
    public StoreUpdateInfo? Available => _available;

    /// <summary>
    /// Starts a background check unless one is running or ran recently. Cheap to call often.
    /// </summary>
    public void CheckIfDue()
    {
        lock (_lock)
        {
            if (_available != null || _checking || DateTime.UtcNow - _lastCheck < CheckInterval)
            {
                return;
            }

            _checking = true;
            _lastCheck = DateTime.UtcNow;
        }

        _ = Task.Run(CheckAsync);
    }

    /// <summary>
    /// Gets the "Update available" item that opens the extension's Store page, or null if
    /// there's no update. The same instance is returned every time.
    /// </summary>
    public ListItem? UpdateItem
    {
        get
        {
            if (_available is not { } update)
            {
                return null;
            }

            lock (_lock)
            {
                return _updateItem ??= CreateListItem(update);
            }
        }
    }

    /// <summary>
    /// Puts the update item at the top of a list page's items when an update is waiting and
    /// the user isn't searching. Also starts a check if one is due.
    /// </summary>
    public IListItem[] WithUpdateItem(IListItem[] items, string? searchText)
    {
        CheckIfDue();
        if (!string.IsNullOrWhiteSpace(searchText) || UpdateItem is not { } updateItem)
        {
            return items;
        }

        return [updateItem, .. items];
    }

    private static ListItem CreateListItem(StoreUpdateInfo update)
    {
        var command = new OpenUrlCommand(StorePageUri())
        {
            Name = "Open in Microsoft Store",
            Result = CommandResult.Dismiss(),
        };

        return new ListItem(command)
        {
            Title = update.Mandatory ? "Update required: NBA Command Palette Extension" : "Update available: NBA Command Palette Extension",
            Subtitle = update.Version is { } version
                ? $"Version {version} is available. Press Enter to get it from the Microsoft Store."
                : "A new version is available. Press Enter to get it from the Microsoft Store.",
            Icon = new IconInfo(""),
            Tags = [new Tag(update.Mandatory ? "Required" : "Update")],
        };
    }

    private static string StorePageUri()
    {
        try
        {
            return $"ms-windows-store://pdp/?PFN={Package.Current.Id.FamilyName}";
        }
        catch (InvalidOperationException)
        {
            // Not running from a package (e.g. a debugger launch); fall back to the Store's updates page.
            return "ms-windows-store://downloadsandupdates";
        }
    }

    private async Task CheckAsync()
    {
        try
        {
            var familyName = Package.Current.Id.FamilyName;
            var updates = await StoreContext.GetDefault().GetAppAndOptionalStorePackageUpdatesAsync();

            // The list can include optional packages; only our own package matters here.
            var update = updates.FirstOrDefault(u => string.Equals(u.Package?.Id?.FamilyName, familyName, StringComparison.OrdinalIgnoreCase));
            if (update == null)
            {
                return;
            }

            _available = new StoreUpdateInfo(FormatVersion(update), update.Mandatory);
            UpdateFound?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            // Not installed from the Store (sideloaded or debug builds), offline, or Store unavailable.
            System.Diagnostics.Debug.WriteLine($"Store update check failed: {ex.Message}");
        }
        finally
        {
            lock (_lock)
            {
                _checking = false;
            }
        }
    }

    private static string? FormatVersion(StorePackageUpdate update)
    {
        try
        {
            var next = update.Package.Id.Version;
            var current = Package.Current.Id.Version;
            if (next.Major == current.Major && next.Minor == current.Minor && next.Build == current.Build && next.Revision == current.Revision)
            {
                return null;
            }

            return $"{next.Major}.{next.Minor}.{next.Build}.{next.Revision}";
        }
        catch (Exception)
        {
            return null;
        }
    }
}
