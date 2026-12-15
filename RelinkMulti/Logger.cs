using System.Drawing;
using Reloaded.Mod.Interfaces;

namespace RelinkMulti;

public static class Logger
{
    public static ILogger Instance { get; set; } = null!;

    private static string WithPrefix(string message) => "[gbfr.multitool] " + message;

    public static void WriteLine(string message, Color? color = null)
    {
        if (color is not null)
        {
            Instance.WriteLine(WithPrefix(message), color.Value);
        }
        else
        {
            Instance.WriteLine(WithPrefix(message));
        }
    }

    public static void Error(string message)
        => WriteLine(message, Color.Red);
}
