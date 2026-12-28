// Compilé pour Windows x64 avec le compilateur .NET Framework local.
using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Reflection;
[assembly:AssemblyTitle("Sylve NSI")]
[assembly:AssemblyVersion("1.0.0.0")]
internal static class Lanceur {
    [STAThread] static int Main(string[] args) {
        bool controle = args.Length == 1 && args[0]=="--controle";
        try {
            string racine=AppDomain.CurrentDomain.BaseDirectory;
            string env=Path.Combine(racine,".env");
            string python=Path.Combine(env,controle?"python.exe":"pythonw.exe");
            string entree=Path.Combine(racine,"Entrainement",controle?"controle_local.py":"demarrage.pyw");
            if(!File.Exists(python)||!File.Exists(entree)||!File.Exists(Path.Combine(racine,"Application","Sylve.exe")))
                throw new FileNotFoundException("Installation incomplète. Relance le programme d’installation.");
            var info=new ProcessStartInfo(python,"-I -B -X utf8 \""+entree+"\"");
            info.UseShellExecute=false;
            info.WorkingDirectory=racine;
            info.CreateNoWindow=true;
            var variables=info.EnvironmentVariables;
            foreach(string nom in new[]{"PYTHONHOME","PYTHONPATH","QT_PLUGIN_PATH","QT_QPA_PLATFORM","QT_QPA_PLATFORM_PLUGIN_PATH","QML2_IMPORT_PATH"})
                variables.Remove(nom);
            variables["PYTHONNOUSERSITE"]="1";
            variables["PYTHONUTF8"]="1";
            variables["PATH"]=env+";"+Path.Combine(env,"Library","bin")+";"+Environment.SystemDirectory+";"+Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            using(var p=Process.Start(info)) {
                if(!controle)return 0;
                p.WaitForExit();
                return p.ExitCode;
            }
        }
        catch(Exception e) {
            if(!controle)MessageBox.Show(e.Message,"Ouvrir Sylve",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}