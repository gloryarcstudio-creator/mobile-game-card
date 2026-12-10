// Мост Unity Ads на Objective-C (Platform/Ads/iOS/UnityAdsBridge.mm) собирается только в проект Xcode.
// Файлы .meta в git нет, поэтому платформу плагина ставим здесь при импорте, а не руками в редакторе.
using UnityEditor;

namespace Fitil.EditorTools
{
    public sealed class NativeImport : AssetPostprocessor
    {
        void OnPreprocessAsset()
        {
            var path = assetPath.Replace('\\', '/');
            if (!path.EndsWith("/Platform/Ads/iOS/UnityAdsBridge.mm")) return;
            var imp = assetImporter as PluginImporter;
            if (imp == null) return;
            imp.SetCompatibleWithAnyPlatform(false);
            imp.SetCompatibleWithEditor(false);
            imp.SetCompatibleWithPlatform(BuildTarget.Android, false);
            imp.SetCompatibleWithPlatform(BuildTarget.StandaloneLinux64, false);
            imp.SetCompatibleWithPlatform(BuildTarget.iOS, true);
        }
    }
}
