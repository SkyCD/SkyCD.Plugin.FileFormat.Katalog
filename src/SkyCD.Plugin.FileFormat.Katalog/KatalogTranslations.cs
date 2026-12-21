using SkyCD.SDK.Localization;
using System;
using SkyCD.SDK.Plugins;

namespace SkyCD.Plugin.FileFormat.Katalog;

public sealed class KatalogTranslations : IPluginCapability
{
    public KatalogTranslations(ITranslationService registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(KatalogTranslations).Assembly,
            "SkyCD.Plugin.FileFormat.Katalog.Translations."));
    }
}
