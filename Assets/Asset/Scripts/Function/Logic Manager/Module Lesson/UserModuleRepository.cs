using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Newtonsoft.Json;

public class UserModuleRepository
{
    private static string JsonPath => Path.Combine(Application.persistentDataPath, "modules.json");
    private static string UserModulesDir => Path.Combine(Application.persistentDataPath, "UserModules");

    private CSSModuleManager.ModuleData[] _builtInModules;

    // ─────────────────────────────────────────────────────────────
    // Init
    // ─────────────────────────────────────────────────────────────

    public void Initialize(CSSModuleManager.ModuleData[] builtInModules)
    {
        _builtInModules = builtInModules;

        if (!Directory.Exists(UserModulesDir))
            Directory.CreateDirectory(UserModulesDir);

        if (!File.Exists(JsonPath))
            Seed();
    }

    private void Seed()
    {
        var root = new ModulesJsonRoot();

        for (int i = 0; i < _builtInModules.Length; i++)
        {
            var entry = new ModuleEntryData
            {
                id = "builtin_" + i,
                name = _builtInModules[i].moduleName,
                isBuiltIn = true,
                builtInArrayIndex = i,
                pages = new List<ModulePageData>()
            };

            for (int j = 0; j < _builtInModules[i].pages.Length; j++)
                entry.pages.Add(new ModulePageData { type = "builtin", builtInIndex = j });

            root.modules.Add(entry);
        }

        WriteJson(root);
    }

    // ─────────────────────────────────────────────────────────────
    // Load
    // ─────────────────────────────────────────────────────────────

    public List<RuntimeModule> LoadAll()
    {
        var json = File.ReadAllText(JsonPath);
        var root = JsonConvert.DeserializeObject<ModulesJsonRoot>(json);
        var result = new List<RuntimeModule>();

        foreach (var entry in root.modules)
        {
            var rm = new RuntimeModule { data = entry, pages = new List<RuntimePage>() };

            foreach (var pageData in entry.pages)
            {
                var sprite = ResolveSprite(pageData, entry.builtInArrayIndex);
                rm.pages.Add(new RuntimePage { data = pageData, sprite = sprite });
            }

            result.Add(rm);
        }

        return result;
    }

    private Sprite ResolveSprite(ModulePageData page, int builtInArrayIndex)
    {
        if (page.type == "builtin")
        {
            if (builtInArrayIndex < 0 || builtInArrayIndex >= _builtInModules.Length) return null;
            var mod = _builtInModules[builtInArrayIndex];
            if (page.builtInIndex < 0 || page.builtInIndex >= mod.pages.Length) return null;
            return mod.pages[page.builtInIndex];
        }

        if (page.type == "file")
        {
            if (!File.Exists(page.filePath)) return null;
            var bytes = File.ReadAllBytes(page.filePath);
            var tex = new Texture2D(2, 2);
            if (!tex.LoadImage(bytes)) return null;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        return null;
    }

    // ─────────────────────────────────────────────────────────────
    // File Operations
    // ─────────────────────────────────────────────────────────────

    public (string destPath, Sprite sprite) CopyAndLoadImage(string sourcePath, string moduleId)
    {
        string dir = Path.Combine(UserModulesDir, moduleId);
        if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        string destPath = Path.Combine(dir, Guid.NewGuid().ToString("N") + ext);
        File.Copy(sourcePath, destPath);

        var pageData = new ModulePageData { type = "file", filePath = destPath };
        var sprite = ResolveSprite(pageData, -1);
        return (destPath, sprite);
    }

    public void DeleteModuleFolder(string moduleId)
    {
        string dir = Path.Combine(UserModulesDir, moduleId);
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    // ─────────────────────────────────────────────────────────────
    // Save
    // ─────────────────────────────────────────────────────────────

    // Used by Edit mode Done: commits the full deferred session state.
    // pendingFiles: file paths copied this session (clean up uncommitted ones).
    // deletedFiles: pre-existing file paths explicitly removed by the user this session.
    public void Commit(List<RuntimeModule> modules, List<string> pendingFiles, List<string> deletedFiles)
    {
        var root = new ModulesJsonRoot();
        var committedPaths = new HashSet<string>();

        foreach (var rm in modules)
        {
            if (rm.pendingDelete)
            {
                DeleteModuleFolder(rm.data.id);
                continue;
            }

            root.modules.Add(rm.data);

            foreach (var pg in rm.pages)
                if (pg.data.type == "file")
                    committedPaths.Add(pg.data.filePath);
        }

        WriteJson(root);

        // Clean up pending files that weren't committed (user added then removed in same session)
        foreach (var path in pendingFiles)
            if (!committedPaths.Contains(path) && File.Exists(path))
                File.Delete(path);

        // Clean up pre-existing file pages the user deleted this session
        foreach (var path in deletedFiles)
            if (File.Exists(path))
                File.Delete(path);
    }

    // Used by Create mode Exit: wipes the entire folder for the abandoned new module.
    public void CleanupCreateSession(string moduleId)
    {
        DeleteModuleFolder(moduleId);
    }

    // Used by Edit mode Exit: removes any files copied this session that are not yet in JSON.
    public void CleanupEditSession(List<string> pendingFiles)
    {
        foreach (var path in pendingFiles)
            if (File.Exists(path))
                File.Delete(path);
    }

    // Used by Create mode Add: appends a single new module entry to the JSON.
    public void AppendModule(ModuleEntryData entry)
    {
        var json = File.ReadAllText(JsonPath);
        var root = JsonConvert.DeserializeObject<ModulesJsonRoot>(json);
        root.modules.Add(entry);
        WriteJson(root);
    }

    // ─────────────────────────────────────────────────────────────
    // Restore
    // ─────────────────────────────────────────────────────────────

    public RuntimeModule GetDefaultBuiltIn(int arrayIndex)
    {
        if (arrayIndex < 0 || arrayIndex >= _builtInModules.Length) return null;

        var builtIn = _builtInModules[arrayIndex];
        var entry = new ModuleEntryData
        {
            id = "builtin_" + arrayIndex,
            name = builtIn.moduleName,
            isBuiltIn = true,
            builtInArrayIndex = arrayIndex,
            pages = new List<ModulePageData>()
        };

        for (int j = 0; j < builtIn.pages.Length; j++)
            entry.pages.Add(new ModulePageData { type = "builtin", builtInIndex = j });

        var rm = new RuntimeModule { data = entry, pages = new List<RuntimePage>() };

        foreach (var pd in entry.pages)
            rm.pages.Add(new RuntimePage { data = pd, sprite = builtIn.pages[pd.builtInIndex] });

        return rm;
    }

    // ─────────────────────────────────────────────────────────────
    // Helpers
    // ─────────────────────────────────────────────────────────────

    private void WriteJson(ModulesJsonRoot root)
    {
        File.WriteAllText(JsonPath, JsonConvert.SerializeObject(root, Formatting.Indented));
    }
}
