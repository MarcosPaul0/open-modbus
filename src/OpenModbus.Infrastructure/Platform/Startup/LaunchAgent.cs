using System.Security;
using OpenModbus.Application.Background;

namespace OpenModbus.Infrastructure.Platform;

/// <summary>The file that macOS starts with the session.</summary>
internal static class LaunchAgent
{
    private const string Name = "openmodbus";

    public static ISystemStart In(string folder, string program)
    {
        var content = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
              <key>Label</key>
              <string>{Name}</string>
              <key>ProgramArguments</key>
              <array>
                <string>{SecurityElement.Escape(program)}</string>
                <string>{StartArguments.BySystem}</string>
              </array>
              <key>RunAtLoad</key>
              <true/>
            </dict>
            </plist>

            """;
        return new FileSystemStart(Path.Combine(folder, $"{Name}.plist"), content, found => found == content);
    }
}
