using System;

internal static class ProbeMain
{
    [STAThread]
    private static int Main()
    {
        try
        {
            Console.WriteLine("Speech check submitted to " + OccularMutation.SpeechProbe.Run(AppDomain.CurrentDomain.BaseDirectory));
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Occular Mutation speech check failed: " + error.Message);
            return 1;
        }
    }
}
