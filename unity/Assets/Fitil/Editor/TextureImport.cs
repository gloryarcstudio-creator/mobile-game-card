// Как Unity берёт картинки из Resources/Art (их делает tools/unity/export_assets.py из WebP веб-версии).
// Картинки рисуются интерфейсом без растягивания до степени двойки, с прозрачностью. На телефонах — сжатие ASTC:
// размер блока — это ручка «качество против веса приложения».
// Мип-уровни (уменьшенные копии) есть у всего, что интерфейс рисует мельче самой картинки: значки талисманов
// 256 → 20 точек, намерения и статусы 128 → 15–26, рисунки карт, рамки. Без них при уменьшении в 2–5 раз
// берутся отдельные точки исходника: значки рябят и светлеют, как лампа в кольце талисмана. Браузер уменьшает
// такие картинки через мип-уровни, поэтому в вебе они гладкие. Не нужны они фонам, большим картинкам (pic/), раскадровкам
// врагов и роликам эффектов: на телефоне те рисуются не мельче исходника, а весят больше всего (мип-уровни
// прибавляют треть; для остальных папок это около 6 МБ из 150).
//   ea/  — раскадровки живых врагов, самая большая часть игры: 6×6 (около 3,6 бита на точку);
//   fx/  — ролики эффектов (свечение, мягкие края): тоже 6×6.
//   bg/, pic/, e/, h/ — большие рисунки: 5×5.
//   остальное (рамки, кнопки, карты, значки) — мелкие детали с чёткими краями: 4×4.
// Поменяли блок — Unity пережмёт картинки при следующем открытии проекта (Assets → Reimport All для верности).
using UnityEditor;

namespace Fitil.EditorTools
{
    public sealed class TextureImport : AssetPostprocessor
    {
        const string Art = "Assets/Fitil/Resources/Art/";
        const string Icons = "Assets/Fitil/Icons/";

        // Номер правил: при его смене Unity заново сжимает все картинки, даже взятые из сохранённой папки Library
        public override uint GetVersion() => 3;

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(Icons))
            {
                // значок приложения: без сжатия, Unity сам уменьшает его до нужных размеров
                var icon = (TextureImporter)assetImporter;
                icon.textureType = TextureImporterType.Default;
                icon.npotScale = TextureImporterNPOTScale.None;
                icon.mipmapEnabled = false;
                icon.alphaIsTransparency = true;
                icon.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (!assetPath.StartsWith(Art)) return;
            var ti = (TextureImporter)assetImporter;
            var rel = assetPath.Substring(Art.Length);
            var big = rel.StartsWith("bg/") || rel.StartsWith("ea/") || rel.StartsWith("fx/") || rel.StartsWith("pic/");
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = !big;
            ti.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = true;
            ti.isReadable = false;
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            // между мип-уровнями плавно: карта в руке растёт при выборе, и резкой смены чёткости не видно
            ti.filterMode = big ? UnityEngine.FilterMode.Bilinear : UnityEngine.FilterMode.Trilinear;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;

            var block = rel.StartsWith("ea/") || rel.StartsWith("fx/") ? TextureImporterFormat.ASTC_6x6
                : rel.StartsWith("bg/") || rel.StartsWith("pic/") || rel.StartsWith("e/") || rel.StartsWith("h/") ? TextureImporterFormat.ASTC_5x5
                : TextureImporterFormat.ASTC_4x4;
            foreach (var platform in new[] { "Android", "iPhone" })
            {
                var ps = ti.GetPlatformTextureSettings(platform);
                ps.overridden = true;
                ps.maxTextureSize = 4096;
                ps.format = block;
                ps.compressionQuality = 50;
                ti.SetPlatformTextureSettings(ps);
            }
        }
    }
}
