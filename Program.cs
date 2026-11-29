using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace CrosshairDot;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // Single instance: a second launch just asks the running one to show its window.
        using var mutex = new Mutex(true, "Dertihair.SingleInstance", out bool created);
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Dertihair.ShowWindow");
        if (!created)
        {
            showEvent.Set();
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool startInTray = args.Contains("--tray");
        var form = new MainForm(startInTray);

        var listener = new Thread(() =>
        {
            try
            {
                while (true)
                {
                    showEvent.WaitOne();
                    try { form.BeginInvoke(new Action(form.ShowFromTray)); } catch { }
                }
            }
            catch { }
        })
        { IsBackground = true };
        listener.Start();

        try
        {
            Application.Run(form);
        }
        catch (Exception ex)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dertihair");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "crash.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n" + ex + "\n\n");
            }
            catch { }
        }
    }
}
