using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
[assembly:AssemblyTitle("Chaos Control")]
[assembly:AssemblyProduct("Chaos Control")]
[assembly:AssemblyVersion("1.7.0.0")]
namespace ChaosControl {
    internal static class App {
        [STAThread] static int Main() {
            Thread.CurrentThread.CurrentCulture=Rules.Br; Thread.CurrentThread.CurrentUICulture=Rules.Br;
            bool primary;
            using(var single=new Mutex(true,@"Local\ChaosControl-PersonalFinance-v1",out primary)) {
                if(!primary) {MessageBox.Show("O Chaos Control já está aberto.","Chaos Control"); return 0;}
                try {
                    string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ChaosControl","financeiro.sqlite3");
                    using(var db=new Database(path)) {var app=new Application(); return app.Run(new MainWindow(db));}
                } catch(Exception ex) { MessageBox.Show("Não foi possível abrir o aplicativo.\n\n"+ex.Message,"Chaos Control",MessageBoxButton.OK,MessageBoxImage.Error); return 1; }
            }
        }
    }
}
