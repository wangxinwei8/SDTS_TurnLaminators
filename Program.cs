using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SDTS_TurnLaminators
{
    internal static class Program
    {
        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Process[] pro = Process.GetProcessesByName("SDTS_TurnLaminators");
            if (pro == null || pro.Length >= 2)
            {
                MessageBox.Show("软件已打开，请勿重复打开！");
                Application.Exit();
                return;
            }
            Application.Run(new Form1());
        }
    }
}
