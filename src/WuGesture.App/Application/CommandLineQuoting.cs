using System.Text;

namespace WuGesture.App;

/// <summary>
/// Quotes one argument with the Windows command-line rules (<c>CommandLineToArgvW</c>), so a path that
/// contains spaces, quotes or a trailing backslash survives being passed to another process.
/// </summary>
internal static class CommandLineQuoting
{
    public static string Quote(string argument)
    {
        if (argument.Length == 0)
        {
            return "\"\"";
        }

        if (argument.IndexOfAny([' ', '\t', '"']) < 0)
        {
            return argument;
        }

        var builder = new StringBuilder(argument.Length + 2);
        builder.Append('"');
        var backslashes = 0;
        foreach (var character in argument)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }

            if (character == '"')
            {
                builder.Append('\\', (backslashes * 2) + 1);
                builder.Append('"');
            }
            else
            {
                builder.Append('\\', backslashes);
                builder.Append(character);
            }

            backslashes = 0;
        }

        builder.Append('\\', backslashes * 2);
        builder.Append('"');
        return builder.ToString();
    }

    public static string Join(IEnumerable<string> arguments)
    {
        return string.Join(' ', arguments.Select(Quote));
    }
}
