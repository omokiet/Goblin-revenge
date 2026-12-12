using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoblinRevenge.Data;
using GoblinRevenge.UI;
using UnityEditor;
using UnityEngine;

namespace GoblinRevenge.Editor
{
    /// <summary>
    /// Giữ SO_SfxLibrary luôn khớp với thư mục Assets/_Project/Audio/SFX:
    /// - Tự chạy khi mở project và mỗi khi thêm / xóa / đổi tên file trong Audio/SFX.
    /// - Gắn SO_SfxLibrary vào SO_UiTheme để GameUi đưa cho Sfx lúc chạy game.
    /// - Chuyển bản SFX cũ ở Assets/_Project/Resources/SFX sang Audio/SFX (MoveAsset, giữ GUID),
    ///   rồi xóa thư mục Resources nếu đã trống (không xóa file nào).
    /// Menu tay: Goblin Revenge/Audio/Refresh SFX Library.
    /// </summary>
    [InitializeOnLoad]
    public static class SfxLibraryBuilder
    {
        public const string SfxFolder = "Assets/_Project/Audio/SFX";
        public const string MusicFolder = "Assets/_Project/Audio/Music";
        private const string MainMenuThemePath = MusicFolder + "/MainMenuTheme.mp3";
        private const string BoardThemePath = MusicFolder + "/BoardTheme.mp3";
        private const string CombatThemePath = MusicFolder + "/CombatTheme.mp3";
        private const string LegacyResourcesFolder = "Assets/_Project/Resources";
        private const string LegacySfxFolder = LegacyResourcesFolder + "/SFX";
        private const string LibraryPath = "Assets/_Project/Data/Audio/SO_SfxLibrary.asset";
        private const string ThemePath = "Assets/_Project/Data/UI/SO_UiTheme.asset";

        private static bool rebuildQueued;

        static SfxLibraryBuilder()
        {
            QueueRebuild();
        }

        [MenuItem("Goblin Revenge/Audio/Refresh SFX Library")]
        public static void RefreshFromMenu()
        {
            Rebuild(logResult: true);
        }

        internal static void QueueRebuild()
        {
            if (rebuildQueued)
            {
                return;
            }

            rebuildQueued = true;
            EditorApplication.delayCall += () =>
            {
                rebuildQueued = false;
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    Rebuild(logResult: false);
                }
            };
        }

        private static void Rebuild(bool logResult)
        {
            try
            {
                MigrateLegacyResources();

                if (!AssetDatabase.IsValidFolder(SfxFolder))
                {
                    if (logResult)
                    {
                        Debug.LogWarning($"[SfxLibraryBuilder] Chưa có thư mục {SfxFolder}.");
                    }

                    return;
                }

                List<AudioClip> clips = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxFolder })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Distinct()
                    .OrderBy(p => p, StringComparer.Ordinal)
                    .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
                    .Where(c => c != null)
                    .ToList();

                SfxLibrarySO library = AssetDatabase.LoadAssetAtPath<SfxLibrarySO>(LibraryPath);
                bool changed = false;
                if (library == null)
                {
                    EnsureFolder(Path.GetDirectoryName(LibraryPath));
                    library = ScriptableObject.CreateInstance<SfxLibrarySO>();
                    library.Clips = clips;
                    AssetDatabase.CreateAsset(library, LibraryPath);
                    changed = true;
                }
                else if (!library.Clips.SequenceEqual(clips))
                {
                    library.Clips = clips;
                    EditorUtility.SetDirty(library);
                    changed = true;
                }

                UiThemeSO theme = AssetDatabase.LoadAssetAtPath<UiThemeSO>(ThemePath);
                if (theme != null)
                {
                    if (theme.SfxLibrary != library)
                    {
                        theme.SfxLibrary = library;
                        EditorUtility.SetDirty(theme);
                        changed = true;
                    }

                    changed |= SyncThemeClip(theme, MainMenuThemePath, ref theme.MainMenuMusic);
                    changed |= SyncThemeClip(theme, BoardThemePath, ref theme.BoardMusic);
                    changed |= SyncThemeClip(theme, CombatThemePath, ref theme.CombatMusic);
                }

                if (changed)
                {
                    AssetDatabase.SaveAssets();
                }

                if (changed || logResult)
                {
                    Debug.Log($"[SfxLibraryBuilder] SO_SfxLibrary: {clips.Count} clip từ {SfxFolder}" +
                              (theme != null ? ", đã gắn vào SO_UiTheme." : $" (không tìm thấy {ThemePath} để gắn)."));
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[SfxLibraryBuilder] Lỗi khi cập nhật SFX: {e.Message}\n{e}");
            }
        }

        private static bool SyncThemeClip(UiThemeSO theme, string assetPath, ref AudioClip targetField)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip == null || targetField == clip)
            {
                return false;
            }

            targetField = clip;
            EditorUtility.SetDirty(theme);
            return true;
        }

        /// <summary>
        /// SFX bản đầu được đặt ở Resources/SFX; nay đã chuyển sang Audio/SFX.
        /// Chuyển từng file sang Audio/SFX (giữ GUID); file trùng tên thì để nguyên và cảnh báo.
        /// Cuối cùng xóa thư mục Resources/SFX và Resources nếu đã trống.
        /// </summary>
        private static void MigrateLegacyResources()
        {
            if (!AssetDatabase.IsValidFolder(LegacySfxFolder))
            {
                return;
            }

            EnsureFolder(SfxFolder);
            string[] legacyPaths = AssetDatabase.FindAssets(string.Empty, new[] { LegacySfxFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !AssetDatabase.IsValidFolder(p))
                .Distinct()
                .ToArray();

            foreach (string path in legacyPaths)
            {
                string target = $"{SfxFolder}/{Path.GetFileName(path)}";
                if (File.Exists(target))
                {
                    // Không tự xóa file của người dùng: để nguyên bản cũ và báo để xử lý tay.
                    Debug.LogWarning($"[SfxLibraryBuilder] {target} đã tồn tại – giữ nguyên {path}, hãy xóa tay nếu không cần.");
                }
                else
                {
                    string error = AssetDatabase.MoveAsset(path, target);
                    if (!string.IsNullOrEmpty(error))
                    {
                        Debug.LogWarning($"[SfxLibraryBuilder] Không chuyển được {path}: {error}");
                    }
                }
            }

            DeleteFolderIfEmpty(LegacySfxFolder);
            DeleteFolderIfEmpty(LegacyResourcesFolder);
            AssetDatabase.Refresh();
            Debug.Log("[SfxLibraryBuilder] Đã chuyển SFX từ Resources/SFX sang Audio/SFX.");
        }

        private static void DeleteFolderIfEmpty(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            bool hasContent = AssetDatabase.FindAssets(string.Empty, new[] { folder }).Length > 0
                              || AssetDatabase.GetSubFolders(folder).Length > 0;
            if (!hasContent)
            {
                AssetDatabase.DeleteAsset(folder);
            }
        }

        private static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }

    /// <summary>Thêm / xóa / đổi tên file trong Audio/SFX → tự cập nhật SO_SfxLibrary.</summary>
    internal class SfxLibraryPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Touches(imported) || Touches(deleted) || Touches(moved) || Touches(movedFrom))
            {
                SfxLibraryBuilder.QueueRebuild();
            }
        }

        private static bool Touches(string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                if (paths[i].StartsWith(SfxLibraryBuilder.SfxFolder + "/", StringComparison.Ordinal)
                    || paths[i].StartsWith(SfxLibraryBuilder.MusicFolder + "/", StringComparison.Ordinal)
                    || paths[i].StartsWith("Assets/_Project/Resources/SFX", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
