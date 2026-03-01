using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Hides the Packages folder from the Project window by removing
/// Packages items from the visible rows list (m_Rows) after Unity
/// builds the tree. The underlying tree data stays intact so
/// FetchData (expand/collapse) works without errors.
/// Toggle via Window > Hide Packages Folder.
/// </summary>
[InitializeOnLoad]
public static class HidePackagesFolder
{
    private const string MenuPath = "Window/Hide Packages Folder";
    private const string PrefKey = "HidePackagesFolder_Enabled";

    private static readonly Type ProjectBrowserType;
    private static double _lastApplyTime;

    static HidePackagesFolder()
    {
        ProjectBrowserType = Type.GetType("UnityEditor.ProjectBrowser,UnityEditor");

        EditorApplication.delayCall += () =>
        {
            Menu.SetChecked(MenuPath, IsEnabled);
        };

        EditorApplication.update += OnUpdate;
    }

    private static bool IsEnabled
    {
        get => EditorPrefs.GetBool(PrefKey, false);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    [MenuItem(MenuPath, priority = 9999)]
    private static void ToggleHidePackages()
    {
        IsEnabled = !IsEnabled;
        Menu.SetChecked(MenuPath, IsEnabled);

        if (IsEnabled)
        {
            ApplyToAllBrowsers();
            Debug.Log("[HidePackagesFolder] Enabled — Packages folder hidden.");
        }
        else
        {
            RestoreAllBrowsers();
            Debug.Log("[HidePackagesFolder] Disabled — Packages folder visible.");
        }
    }

    private static void OnUpdate()
    {
        if (!IsEnabled) return;
        if (EditorApplication.timeSinceStartup - _lastApplyTime < 0.1) return;
        _lastApplyTime = EditorApplication.timeSinceStartup;
        ApplyToAllBrowsers();
    }

    private static void ApplyToAllBrowsers()
    {
        if (ProjectBrowserType == null) return;

        var browsers = Resources.FindObjectsOfTypeAll(ProjectBrowserType);
        foreach (var browser in browsers)
        {
            bool changed = false;
            changed |= RemovePackagesSectionFromTree(browser, "m_AssetTree");
            changed |= RemovePackagesSectionFromTree(browser, "m_FolderTree");

            if (changed)
                ((EditorWindow)browser).Repaint();
        }
    }

    private static void RestoreAllBrowsers()
    {
        if (ProjectBrowserType == null) return;

        var browsers = Resources.FindObjectsOfTypeAll(ProjectBrowserType);
        foreach (var browser in browsers)
        {
            // Trigger a full data refresh so Packages rows are rebuilt
            var dataSource = GetDataSource(browser, "m_AssetTree");
            InvokeFetchData(dataSource);
            dataSource = GetDataSource(browser, "m_FolderTree");
            InvokeFetchData(dataSource);
            ((EditorWindow)browser).Repaint();
        }
    }

    /// <summary>
    /// Removes the Packages section from the visible rows list (m_Rows).
    /// Uses depth to detect the Packages root and all its children in the flat list.
    /// </summary>
    private static bool RemovePackagesSectionFromTree(UnityEngine.Object browser, string treeFieldName)
    {
        var dataSource = GetDataSource(browser, treeFieldName);
        if (dataSource == null) return false;

        var rowsField = FindFieldInHierarchy(dataSource.GetType(), "m_Rows");
        if (rowsField == null) return false;

        var rows = rowsField.GetValue(dataSource) as IList;
        if (rows == null || rows.Count == 0) return false;

        // Find the "Packages" root item (depth 0) and remove it
        // plus all subsequent items until the next depth-0 item or end of list.
        int packagesStart = -1;
        int packagesEnd = rows.Count;

        for (int i = 0; i < rows.Count; i++)
        {
            var item = rows[i];
            string name = GetDisplayName(item);
            int depth = GetDepth(item);

            if (packagesStart < 0)
            {
                // Looking for the Packages root
                if (name == "Packages" && depth == 0)
                    packagesStart = i;
            }
            else
            {
                // Found Packages — scan until next depth-0 item
                if (depth == 0)
                {
                    packagesEnd = i;
                    break;
                }
            }
        }

        if (packagesStart < 0) return false;

        // Remove the entire Packages section (root + children) in reverse
        for (int i = packagesEnd - 1; i >= packagesStart; i--)
            rows.RemoveAt(i);

        return true;
    }

    private static string GetDisplayName(object treeViewItem)
    {
        var prop = treeViewItem.GetType().GetProperty("displayName",
            BindingFlags.Public | BindingFlags.Instance);
        return prop?.GetValue(treeViewItem) as string;
    }

    private static int GetDepth(object treeViewItem)
    {
        var prop = treeViewItem.GetType().GetProperty("depth",
            BindingFlags.Public | BindingFlags.Instance);
        if (prop != null)
        {
            var val = prop.GetValue(treeViewItem);
            if (val is int d) return d;
        }
        return -1;
    }

    private static object GetDataSource(UnityEngine.Object browser, string treeFieldName)
    {
        var field = ProjectBrowserType.GetField(treeFieldName,
            BindingFlags.NonPublic | BindingFlags.Instance);
        if (field == null) return null;

        var tree = field.GetValue(browser);
        if (tree == null) return null;

        var dataProp = tree.GetType().GetProperty("data",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        return dataProp?.GetValue(tree);
    }

    private static void InvokeFetchData(object dataSource)
    {
        if (dataSource == null) return;
        var fetchData = dataSource.GetType().GetMethod("FetchData",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        fetchData?.Invoke(dataSource, null);
    }

    private static FieldInfo FindFieldInHierarchy(Type type, string fieldName)
    {
        while (type != null && type != typeof(object))
        {
            var field = type.GetField(fieldName,
                BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (field != null) return field;
            type = type.BaseType;
        }
        return null;
    }
}
