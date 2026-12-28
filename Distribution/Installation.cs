// Sylve NSI, programme d'installation utilisateur, hors ligne, Windows x64.
// Les deux archives sont des ressources internes. Aucun script distant.
using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Reflection;
using System.Globalization;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Collections.Generic;
[assembly:AssemblyTitle("Installer Sylve NSI")]
[assembly:AssemblyVersion("1.0.0.0")]

internal static class Installation
{
    internal static readonly string Base=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SylveNSI");
    internal static readonly string Bureau=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    internal static readonly long Octets=new FileInfo(Assembly.GetExecutingAssembly().Location).Length;
    internal static readonly CultureInfo Culture=CultureInfo.GetCultureInfo("fr-FR");
    internal static string Mo(long octets) {
        return (octets/1000000.0).ToString("N2",Culture)+" Mo";
    }
    internal static string Nombre(long n) { return n.ToString("N0",Culture); }
    private static string Verifier(Stream data) {
        using(var sha=SHA256.Create()) {
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
        }
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern uint GetShortPathName(string original,StringBuilder sortie,uint longueur);
    static bool Ascii(string texte) {
        foreach(char c in texte)if(c>127)return false;
        return true;
    }
    static void EmplacementUnity(string versions) {
        if(Ascii(versions))return;
        var sortie=new StringBuilder(32768);
        uint n=GetShortPathName(versions,sortie,(uint)sortie.Capacity);
        if(n==0||n>=sortie.Capacity||!Ascii(sortie.ToString()))
            throw new IOException("Le lecteur Unity de ce disque ne reconnaît pas tous les caractères de ce chemin. Choisis un dossier accessible sans accent pour que le calcul démarre.");
    }
    private static void Exiger(bool ok,string cause) { if(!ok)throw new InvalidDataException(cause); }
    internal static string Version(string a) { return Path.Combine(a,"versions",Paquet.Numero); }
    private static void Extraire(string archive,string hash,long attendu,string sortie,long decalage,Action<int,string> informer) {
        var prefixe=Path.GetFullPath(sortie)+Path.DirectorySeparatorChar;
        string message=archive=="Moteur.zip"?"Python et calcul sur processeur":"Sylve, lecteur Unity et exemples";
        using(var flux=Assembly.GetExecutingAssembly().GetManifestResourceStream(archive)) {
            Exiger(flux!=null,"Ressource interne absente.");
            informer((int)(94*decalage/Paquet.Total),"Contrôle de l’archive  ·  "+message);
            Exiger(Verifier(flux)==hash,"Archive endommagée. Télécharge à nouveau le fichier depuis sa source.");
            flux.Position=0;
            using(var zip=new ZipArchive(flux,ZipArchiveMode.Read,false)) {
                long n=0;
                var tampon=new byte[131072];
                int dernier=-1;
                foreach(var e in zip.Entries) {
                    var relatif=e.FullName.Replace('/','\\');
                    Exiger(!Path.IsPathRooted(relatif)&&!relatif.Contains(":")&&!relatif.Contains("..\\")&&e.Name!="","Chemin d’installation non valide.");
                    string cible=Path.GetFullPath(Path.Combine(sortie,relatif));
                    Exiger(cible.StartsWith(prefixe,StringComparison.OrdinalIgnoreCase),"Chemin en dehors du paquet.");
                    Directory.CreateDirectory(Path.GetDirectoryName(cible));
                    using(var entree=e.Open())
                    using(var fichier=new FileStream(cible,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536)) {
                        int k;
                        while((k=entree.Read(tampon,0,tampon.Length))>0) {
                            n+=k;
                            Exiger(n<=attendu,"Archive plus volumineuse que prévu.");
                            fichier.Write(tampon,0,k);
                            int taux=(int)(94*(decalage+n)/Paquet.Total);
                            if(taux!=dernier){informer(taux,message);dernier=taux;}
                        }
                        Exiger(fichier.Length==e.Length,"Extraction incomplète.");
                    }
                }
                Exiger(n==attendu,"Taille finale inattendue. Relance le programme d’installation.");
            }
        }
    }
    private static bool Lien(string dossier,string raccourcis,string parent) {
        if(string.IsNullOrEmpty(raccourcis)||!Directory.Exists(raccourcis))return false;
        string exe=Path.Combine(dossier,"Sylve NSI.exe");
        string versions=Path.GetFullPath(Path.Combine(parent,"versions"))+Path.DirectorySeparatorChar;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try {
            for(int i=1;i<=12;i++) {
                string nom="Sylve NSI"+(i==1?"":" ("+i+")")+".lnk";
                string dest=Path.Combine(raccourcis,nom);
                dynamic lien=shell.CreateShortcut(dest);
                try {
                    if(File.Exists(dest)) {
                        string ancien=(string)lien.TargetPath;
                        if(string.IsNullOrEmpty(ancien)||!Path.GetFullPath(ancien).StartsWith(versions,StringComparison.OrdinalIgnoreCase)||
                           Path.GetFileName(ancien)!="Sylve NSI.exe")continue;
                    }
                    lien.TargetPath=exe;
                    lien.Arguments="";
                    lien.WorkingDirectory=dossier;
                    lien.Description="Sylve NSI • Apprendre par renforcement";
                    lien.IconLocation=Path.Combine(dossier,"Entrainement","Sylve.ico")+",0";
                    lien.Save();
                    return File.Exists(dest);
                } finally { Marshal.FinalReleaseComObject(lien); }
            }
        } finally { Marshal.FinalReleaseComObject(shell); }
        return false;
    }
    internal static string Installer(string racine,string bureau,Action<int,string> informer,out bool lien) {
        racine=Path.GetFullPath(racine);
        var versions=Path.Combine(racine,"versions");
        string dossier=Version(racine);
        string attente=Path.Combine(versions,".part-"+Guid.NewGuid().ToString("N").Substring(0,12));
        string donnees=Path.Combine(racine,"Donnees");
        if(Math.Max(dossier.Length,attente.Length)+1+Paquet.Chemin>=258)
            throw new PathTooLongException("Le chemin est trop long. Choisis un dossier personnel plus court.");
        Directory.CreateDirectory(versions);
        EmplacementUnity(versions);
        Directory.CreateDirectory(donnees);
        foreach(var nom in new[]{"Experiences","Sessions","Comparaisons","Profils"})Directory.CreateDirectory(Path.Combine(donnees,nom));
        if(!Directory.Exists(dossier)) {
            var unite=new DriveInfo(Path.GetPathRoot(versions));
            if(unite.AvailableFreeSpace<Paquet.Total+100000000L)
                throw new IOException("Espace disque insuffisant. Il faut au moins "+Mo(Paquet.Total+100000000L)+" disponibles.");
            if(Directory.Exists(attente))throw new IOException("Dossier temporaire déjà utilisé.");
            Directory.CreateDirectory(attente);
            try {
                Extraire("Moteur.zip",Paquet.EmpreinteMoteur,Paquet.TailleMoteur,attente,0,informer);
                Extraire("Sylve.zip",Paquet.EmpreinteJeu,Paquet.TailleJeu,attente,Paquet.TailleMoteur,informer);
                informer(95,"Vérification des fichiers de démarrage");
                Exiger(File.Exists(Path.Combine(attente,"installation.sylve-nsi"))&&
                       File.Exists(Path.Combine(attente,".env","pythonw.exe"))&&
                       File.Exists(Path.Combine(attente,"Application","Sylve.exe"))&&
                       File.Exists(Path.Combine(attente,"Sylve NSI.exe")),"Paquet incomplet.");
                Directory.Move(attente,dossier);
            } catch {
                // Seule la copie inachevée créée par cet appel est effacée.
                // Les versions antérieures et les données ne sont jamais touchées.
                if(Directory.Exists(attente) && Path.GetDirectoryName(Path.GetFullPath(attente))==versions &&
                    Path.GetFileName(attente).StartsWith(".part-") &&
                    (File.GetAttributes(attente)&FileAttributes.ReparsePoint)==0) {
                    try { Directory.Delete(attente,true); } catch { }
                }
                throw;
            }
        } else {
            Exiger(File.Exists(Path.Combine(dossier,"installation.sylve-nsi")) && File.Exists(Path.Combine(dossier,"Sylve NSI.exe")),
                "Il existe déjà un dossier incomplet à cet emplacement. Choisis un autre emplacement.");
        }
        informer(98,"Raccourci du Bureau");
        try { lien=Lien(dossier,bureau,racine); } catch { lien=false; }
        informer(100,"Installation terminée");
        return dossier;
    }
}
internal sealed class FenetreInstallation : Form
{
    readonly Color pin=Color.FromArgb(18,54,47), vert=Color.FromArgb(19,111,88), encre=Color.FromArgb(24,47,41),
                   doux=Color.FromArgb(80,104,96);
    readonly ProgressBar barre=new ProgressBar();
    readonly Button action=new Button(), autre=new Button();
    readonly Label etat, lieu;
    string racine=Installation.Base, version;
    bool occupe;
    Label Texte(Control parent,string txt,int x,int y,int largeur,int hauteur,float pt,Color c,bool gras) {
        var label=new Label{Text=txt,AutoSize=false,BackColor=Color.Transparent,ForeColor=c,
            Font=new Font("Segoe UI",pt,gras?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft,
            Location=new Point(x,y),Size=new Size(largeur,hauteur),UseMnemonic=false};
        parent.Controls.Add(label);
        return label;
    }
    void Ligne(int i,string titre,string detail,long paquet,long installe) {
        int y=170+i*68;
        Texte(this,titre,31,y,365,25,11,encre,true);
        Texte(this,detail,31,y+24,373,23,9,doux,false);
        Texte(this,Installation.Mo(paquet),402,y,108,32,10,encre,true).TextAlign=ContentAlignment.MiddleRight;
        Texte(this,Installation.Mo(installe),517,y,111,32,10,encre,true).TextAlign=ContentAlignment.MiddleRight;
    }
    void Bouton(Button b,string txt,int x,int y,int l,Color fond,Color texte) {
        b.SetBounds(x,y,l,42);
        b.Text=txt;b.Font=new Font("Segoe UI",10.25f,FontStyle.Bold);b.UseVisualStyleBackColor=false;
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.BackColor=fond;b.ForeColor=texte;b.Cursor=Cursors.Hand;
        Controls.Add(b);
    }
    internal FenetreInstallation() {
        Text="Installer Sylve NSI";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font=new Font("Segoe UI",10);
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(660,554);
        BackColor=Color.FromArgb(248,250,247);
        FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen;
        MaximizeBox=false;
        var bandeau=new Panel {BackColor=pin,Bounds=new Rectangle(0,0,660,111)};
        Controls.Add(bandeau);
        bandeau.Controls.Add(new PictureBox{Location=new Point(28,27),Size=new Size(58,58),SizeMode=PictureBoxSizeMode.Zoom,Image=Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("Sylve.png"))});
        Texte(bandeau,"Sylve",100,11,220,53,24,Color.White,true);
        Texte(bandeau,"ATELIER NSI    /    WINDOWS x64",104,62,310,25,9,Color.FromArgb(175,223,202),true);
        Texte(bandeau,Installation.Mo(Installation.Octets),391,15,236,44,20,Color.White,true).TextAlign=ContentAlignment.MiddleRight;
        Texte(bandeau,Installation.Nombre(Installation.Octets)+" octets  ·  1 fichier",354,61,272,25,9.5f,Color.FromArgb(213,237,226),false).TextAlign=ContentAlignment.MiddleRight;
        Texte(this,"CONTENU DU FICHIER",31,127,300,30,9,vert,true);
        Texte(this,"COMPRESSÉ",393,127,117,30,9,vert,true).TextAlign=ContentAlignment.MiddleRight;
        Texte(this,"INSTALLÉ",519,127,109,30,9,vert,true).TextAlign=ContentAlignment.MiddleRight;
        Ligne(0,"Application et simulation","Lecteur Unity, personnages, exemples et guide",Paquet.Jeu,Paquet.TailleJeu);
        Ligne(1,"Environnement de calcul","Python 3.10, PyTorch CPU, PySide6 et ML-Agents",Paquet.Moteur,Paquet.TailleMoteur);
        var bilan=new Panel {Bounds=new Rectangle(30,306,600,74),BackColor=Color.FromArgb(226,240,229)};
        Controls.Add(bilan);
        Texte(bilan,Installation.Mo(Paquet.Total)+" de fichiers installés   ·   0 octet à télécharger en plus",14,5,574,32,10.5f,vert,true);
        Texte(bilan,"Les expériences se conservent dans Donnees. Leur taille augmente à chaque sauvegarde.",14,33,570,35,9,encre,false);
        lieu=Texte(this,"",31,391,595,25,9,doux,false);
        lieu.AutoEllipsis=true;
        Emplacement();
        barre.SetBounds(32,429,596,8);
        barre.Style=ProgressBarStyle.Continuous;
        Controls.Add(barre);
        etat=Texte(this,"Installation pour ce compte Windows avec raccourci sur le Bureau.",30,444,604,41,9.5f,doux,false);
        Bouton(autre,"Changer de dossier",31,491,191,Color.FromArgb(229,236,230),encre);
        Bouton(action,"Installer Sylve",419,491,209,vert,Color.White);
        autre.Click+=delegate {
            if(version!=null){Process.Start("explorer.exe","\""+version+"\"");return;}
            using(var choix=new FolderBrowserDialog{Description="Choisis le dossier parent. SylveNSI sera créé à l’intérieur.",ShowNewFolderButton=true}) {
                if(choix.ShowDialog(this)==DialogResult.OK) {
                    racine=Path.Combine(choix.SelectedPath,"SylveNSI");
                    Emplacement();
                }
            }
        };
        action.Click+=Agir;
        FormClosing+=delegate(object sender,FormClosingEventArgs e) {e.Cancel=occupe;};
        AcceptButton=action;
    }
    void Emplacement(){lieu.Text="Dossier   "+racine;}
    internal void Apercu() {
        StartPosition=FormStartPosition.Manual;
        Location=new Point(-16000,-16000);
        ShowInTaskbar=false;
        lieu.Text=@"Dossier    %LOCALAPPDATA%\SylveNSI";
        Show();
        Application.DoEvents();
        PerformLayout();
        Refresh();
    }
    async void Agir(object sender,EventArgs args) {
        if(occupe)return;
        try {
            if(version!=null) {
                Process.Start(new ProcessStartInfo(Path.Combine(version,"Sylve NSI.exe")){WorkingDirectory=version,UseShellExecute=false});
                Close();return;
            }
            occupe=true;
            action.Enabled=autre.Enabled=false;
            action.Text="Installation…";
            bool raccourci=false;
            version=await Task.Run(()=>Installation.Installer(racine,Installation.Bureau,(n,texte)=>{
                BeginInvoke((Action)delegate {barre.Value=n;etat.Text=texte+"  ·  "+n+" %";});
            },out raccourci));
            barre.Value=100;
            etat.Text=raccourci?"Sylve est prêt. Le raccourci du Bureau donne accès au lanceur.":"Sylve est prêt. Raccourci indisponible sur ce Bureau. Ouvre le dossier pour le retrouver.";
            action.Text="Ouvrir Sylve";
            autre.Text="Ouvrir le dossier";
        } catch(Exception e) {
            action.Text=version==null?"Réessayer":"Ouvrir Sylve";
            etat.Text="Une étape a échoué. Les expériences enregistrées restent disponibles.";
            MessageBox.Show(this,e.Message,"Sylve NSI",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        } finally {occupe=false;action.Enabled=autre.Enabled=true;}
    }
}

internal static class Programme
{
    [STAThread] static int Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==2&&args[0]=="--verifier") {
            // Le test n'écrit que dans un dossier neuf, jamais sur le Bureau.
            string r=Path.GetFullPath(args[1]);
            if(Directory.Exists(r)||File.Exists(r))return 2;
            Directory.CreateDirectory(r);
            try {
                string bureau=Path.Combine(r,"Bureau-test");
                Directory.CreateDirectory(bureau);
                bool lien;
                string d=Installation.Installer(r,bureau,(n,t)=>{},out lien);
                File.WriteAllText(Path.Combine(r,"version.txt"),d,Encoding.UTF8);
                var info=new ProcessStartInfo(Path.Combine(d,"Sylve NSI.exe"),"--controle"){WorkingDirectory=d,UseShellExecute=false,CreateNoWindow=true};
                using(var p=Process.Start(info)) { p.WaitForExit(); if(p.ExitCode!=0)return 5; }
                return lien?0:4;
            } catch(Exception e){File.WriteAllText(Path.Combine(r,"incident.txt"),e.ToString());return 1;}
        }
        if(args.Length==2&&args[0]=="--apercu"&&!File.Exists(args[1])&&Path.GetExtension(args[1])==".png") {
            using(var f=new FenetreInstallation()) {
                f.Apercu();
                using(var bmp=new Bitmap(f.Width,f.Height)) {
                    f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));
                    bmp.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            return 0;
        }
        if(args.Length!=0)return 3;
        Application.Run(new FenetreInstallation());
        return 0;
    }
}
