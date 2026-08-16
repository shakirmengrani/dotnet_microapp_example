using System.Text.Json;
using Microsoft.Extensions.Hosting;

namespace brokerage.user.Authorization;

public class PermissionStore
{
    private readonly string _filePath;
    private PermissionsConfig _config = new();

    public PermissionStore(IHostEnvironment env)
    {
        _filePath = Path.Combine(env.ContentRootPath, "permissions.json");
        LoadPermissions();
        WatchFile();
    }

    private void LoadPermissions()
    {
        if (!File.Exists(_filePath))
        {
            Console.WriteLine($"[Permissions] Flat file not found at: {_filePath}");
            return;
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            var parsed = JsonSerializer.Deserialize<PermissionsConfig>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (parsed != null)
            {
                _config = parsed;
                Console.WriteLine("[Permissions] permissions.json successfully loaded.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Permissions] Error parsing permissions.json: {ex.Message}");
        }
    }

    private void WatchFile()
    {
        // Auto-reload permissions in memory if the file is edited without restarting the app
        var directory = Path.GetDirectoryName(_filePath);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return;

        var watcher = new FileSystemWatcher(directory, Path.GetFileName(_filePath))
        {
            NotifyFilter = NotifyFilters.LastWrite
        };

        watcher.Changed += (s, e) =>
        {
            Thread.Sleep(100); // Brief delay for file write completion
            LoadPermissions();
        };

        watcher.EnableRaisingEvents = true;
    }

    public bool RoleHasPermission(string role, string permission)
    {
        if (_config.Roles.TryGetValue(role, out var permissions))
        {
            return permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
        }
        return false;
    }

    public IEnumerable<string> GetPermissionsForRoles(IEnumerable<string> roles)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var role in roles)
        {
            if (_config.Roles.TryGetValue(role, out var permissions))
            {
                foreach (var p in permissions)
                    result.Add(p);
            }
        }
        return result;
    }
}