using SkyCD.SDK.Services;
using System;
using SkyCD.SDK.Capabilities;
using SkyCD.SDK.Localization;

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
