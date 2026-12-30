using OpenModbus.Application.Configuration;

namespace OpenModbus.Desktop.Screens.Settings;

/// <summary>A language by its own name, so that anyone finds theirs in any language.</summary>
internal sealed record LanguageOption(Language Language, string Name);
