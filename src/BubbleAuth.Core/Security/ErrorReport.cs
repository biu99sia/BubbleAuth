using System.Diagnostics;
using System.Text;

namespace BubbleAuth.Core.Security;

public static class ErrorReport
{
    public static string Format(Exception error)
    {
        // Messages can contain provisioning data. Keep only metadata and frames without file paths.
        var report = new StringBuilder();
        for (Exception? current = error; current != null; current = current.InnerException)
        {
            if (current != error) report.Append("Inner exception: ");
            report.AppendLine($"{current.GetType().FullName} (0x{current.HResult:X8})");
            report.AppendLine(new StackTrace(current, false).ToString());
        }
        return report.ToString();
    }
}
