using System;
using System.Windows.Forms;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, args) =>
        {
            MessageBox.Show(
                $"未預期 UI 執行緒例外：\r\n{args.Exception.Message}",
                "CiA EDS Editor 錯誤",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        };

        try
        {
            Application.Run(new MainForm());
        }
        finally
        {
            UiPalette.DisposeSharedResources();
        }
    }
}
