using System;
using System.Windows.Forms;
using CertManager.Forms;

namespace CertManager
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }
}
