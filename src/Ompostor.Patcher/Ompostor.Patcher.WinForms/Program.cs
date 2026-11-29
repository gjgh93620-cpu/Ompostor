using System;
using System.Windows.Forms;
using Ompostor.Patcher.WinForms.Forms;

namespace Ompostor.Patcher.WinForms
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new FrmMain());
        }
    }
}
