using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ModulePageData
{
    public string type;         // "builtin" or "file"
    public int builtInIndex;    // index in the original Sprite[] of the built-in module
    public string filePath;     // absolute path to the copied image file (if type == "file")
}

[Serializable]
public class ModuleEntryData
{
    public string id;
    public string name;
    public bool isBuiltIn;
    public int builtInArrayIndex;   // index into CSSModuleManager.modules[] if isBuiltIn
    public List<ModulePageData> pages = new List<ModulePageData>();
}

[Serializable]
public class ModulesJsonRoot
{
    public List<ModuleEntryData> modules = new List<ModuleEntryData>();
}

public class RuntimePage
{
    public ModulePageData data;
    public Sprite sprite;
    public bool isPendingFile; // copied this session, not yet committed to JSON
}

public class RuntimeModule
{
    public ModuleEntryData data;
    public List<RuntimePage> pages = new List<RuntimePage>();
    public bool pendingDelete;

    public RuntimeModule DeepCopy()
    {
        var copy = new RuntimeModule
        {
            pendingDelete = pendingDelete,
            data = new ModuleEntryData
            {
                id = data.id,
                name = data.name,
                isBuiltIn = data.isBuiltIn,
                builtInArrayIndex = data.builtInArrayIndex,
                pages = new List<ModulePageData>()
            },
            pages = new List<RuntimePage>()
        };

        for (int i = 0; i < pages.Count; i++)
        {
            var pageDataCopy = new ModulePageData
            {
                type = pages[i].data.type,
                builtInIndex = pages[i].data.builtInIndex,
                filePath = pages[i].data.filePath
            };
            copy.data.pages.Add(pageDataCopy);
            copy.pages.Add(new RuntimePage
            {
                data = pageDataCopy,
                sprite = pages[i].sprite,
                isPendingFile = pages[i].isPendingFile
            });
        }

        return copy;
    }
}
