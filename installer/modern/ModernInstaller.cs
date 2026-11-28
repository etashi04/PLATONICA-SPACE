using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

// Native UI shared by all seven released games. The existing, verified patch
// backend is embedded unchanged (except the separately rebuilt UTS title fix).
internal static class ModernInstaller
{
    internal static Dictionary<string, string> Config;
    internal static string Get(string key) { string v; return Config.TryGetValue(key, out v) ? v : ""; }
    internal static Stream Resource(string name) { var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name); if(s==null)throw new InvalidDataException("설치기 리소스가 없습니다: "+name);return s; }
    internal static string Digest(Stream s) { using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant(); }
    internal static string DigestFile(string p) { using(var f=File.OpenRead(p))return Digest(f); }
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static int Main(string[] args)
    {
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true});
        Console.SetError(new StreamWriter(Console.OpenStandardError(),new UTF8Encoding(false)){AutoFlush=true});
        try {
            using(var r=new StreamReader(Resource("GameConfig"))) Config=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(r.ReadToEnd());
            if(args.Length==4 && args[0]=="/engine")return Engine(args[1],args[2],args[3]);
            if(args.Length==2 && args[0]=="/check") { Console.WriteLine(Recognize(args[1]));return 0; }
            if(args.Length==2 && args[0]=="/state") { Console.WriteLine(IsInstalled(Recognize(args[1]))?"installed":"not-installed");return 0; }
            if(args.Length==2 && (args[0]=="/install"||args[0]=="/restore")) {
                RunBackend(Recognize(args[1]),args[0],delegate(string line){Console.WriteLine(line);});return 0;
            }
            SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length>=2 && args[0]=="/render") {
                float scale=args.Length>2?float.Parse(args[2],CultureInfo.InvariantCulture):1F;
                string state=args.Length>3?args[3]:"empty";
                using(var form=new PatchWindow(scale)) {
                    form.PreparePreview(state);form.CreateControl();
                    using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));using(var graphics=Graphics.FromImage(bitmap))form.DrawPreviewChildren(form,graphics,Point.Empty);bitmap.Save(args[1],ImageFormat.Png);}
                    form.WriteLayout(args[1]+".json");
                }
                return 0;
            }
            if(args.Length!=0)throw new ArgumentException("올바르지 않은 실행 인수입니다.");
            float dpi;using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=Math.Max(1F,g.DpiX/96F);
            Application.Run(new PatchWindow(dpi));return 0;
        }catch(Exception e){Console.Error.WriteLine(Unwrap(e).Message);return 1;}
    }
    internal static Exception Unwrap(Exception e){while(e is TargetInvocationException && e.InnerException!=null)e=e.InnerException;return e;}
    internal static string Recognize(string text)
    {
        if(string.IsNullOrWhiteSpace(text))throw new IOException("경로를 다시 설정해주세요");
        string root=Path.GetFullPath(text.Trim().Trim('"')).TrimEnd(Path.DirectorySeparatorChar);
        if(!Directory.Exists(root))throw new IOException("경로를 다시 설정해주세요");
        string exe=Path.Combine(root,Get("exe"));
        using(var f=File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) {
            if(f.Length<64 || f.ReadByte()!=77 || f.ReadByte()!=90)throw new IOException("경로를 다시 설정해주세요");
        }
        if(Get("data")!="" && !Directory.Exists(Path.Combine(root,Get("data"))))throw new IOException("경로를 다시 설정해주세요");
        return root;
    }
    internal static bool IsInstalled(string root)
    {
        // Only an exact full payload match lights the capsule on reopening.
        try {
            int count=0;using(var reader=new StreamReader(Resource("PatchedFiles"))) {
                string line;while((line=reader.ReadLine())!=null){if(line.Length==0)continue;var p=line.Split('\t');if(p.Length!=2)return false;
                    string file=Path.GetFullPath(Path.Combine(root,p[0].Replace('/',Path.DirectorySeparatorChar)));
                    if(!file.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)||!File.Exists(file)||DigestFile(file)!=p[1])return false;count++;
                }
            }
            return count>0;
        } catch(IOException){return false;} catch(UnauthorizedAccessException){return false;}
    }
    static string Quote(string value)
    {
        var b=new StringBuilder("\"");int slash=0;
        foreach(char c in value){if(c=='\\'){slash++;continue;}if(c=='"'){b.Append('\\',slash*2+1);b.Append(c);}else{b.Append('\\',slash);b.Append(c);}slash=0;}
        b.Append('\\',slash*2);return b.Append('"').ToString();
    }
    internal static void RunBackend(string root,string mode,Action<string> progress)
    {
        string key;using(var input=new MemoryStream(Encoding.UTF8.GetBytes(root.ToUpperInvariant())))key=Digest(input);
        using(var mutex=new Mutex(false,"Local\\EtashiPatch_"+key)) {
            bool locked=false;
            try{try{locked=mutex.WaitOne(0);}catch(AbandonedMutexException){locked=true;}
                if(!locked)throw new IOException("같은 게임의 설치·복구 작업이 이미 실행 중입니다.");
                RunBackendUnlocked(root,mode,progress);
            }finally{if(locked)mutex.ReleaseMutex();}
        }
    }
    static void RunBackendUnlocked(string root,string mode,Action<string> progress)
    {
        if(mode!="/install"&&mode!="/restore")throw new ArgumentException("작업 모드 오류");
        foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Get("exe")))) {p.Dispose();throw new IOException("게임을 종료한 뒤 다시 시도해 주세요.");}
        string tempRoot=Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\')+"\\";
        string temp=Path.Combine(tempRoot,"EtashiPatch_"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try {
            progress("설치 데이터를 확인하고 있습니다.");
            string core=Path.Combine(temp,"PatchCore.exe");
            using(var input=Resource("PatchCore"))using(var output=File.Create(core))input.CopyTo(output);
            if(DigestFile(core)!=Get("coreHash"))throw new IOException("설치기 데이터가 손상되었습니다.");
            var psi=new ProcessStartInfo(Application.ExecutablePath,"/engine "+Quote(core)+" "+Quote(mode)+" "+Quote(root));
            psi.UseShellExecute=false;psi.CreateNoWindow=true;psi.WorkingDirectory=temp;
            psi.RedirectStandardOutput=true;psi.RedirectStandardError=true;
            psi.StandardOutputEncoding=Encoding.UTF8;psi.StandardErrorEncoding=Encoding.UTF8;
            using(var child=Process.Start(psi)) {
                Task<string> error=child.StandardError.ReadToEndAsync();
                string line;while((line=child.StandardOutput.ReadLine())!=null)if(line.Trim().Length!=0)progress(line);
                child.WaitForExit();string detail=error.Result;
                if(child.ExitCode!=0)throw new IOException(string.IsNullOrWhiteSpace(detail)?"설치·복구 작업을 완료하지 못했습니다.":detail.Trim());
            }
            if(mode=="/install"&&!IsInstalled(root))throw new IOException("적용 파일 확인에 실패했습니다. 백업을 보존하고 다시 확인해 주세요.");
        }finally {
            string full=Path.GetFullPath(temp);
            if(full.StartsWith(tempRoot,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(full).StartsWith("EtashiPatch_",StringComparison.Ordinal)&&Directory.Exists(full))Directory.Delete(full,true);
        }
    }
    static object Call(Type type,object instance,string method,params object[] args)
    {
        var m=type.GetMethod(method,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance);
        if(m==null)throw new MissingMethodException(type.FullName,method);
        return m.Invoke(instance,args);
    }
    static int Engine(string file,string mode,string root)
    {
        if(mode!="/install"&&mode!="/restore")throw new ArgumentException("작업 모드 오류");
        if(DigestFile(file)!=Get("coreHash"))throw new IOException("설치기 데이터가 손상되었습니다.");
        var asm=Assembly.LoadFile(Path.GetFullPath(file));
        string game=Get("repo");
        if(game=="U-TSU-TSU-TSU") {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var form=(Form)Activator.CreateInstance(asm.GetType("Program+InstallerForm",true),true))
                Call(form.GetType(),form,"RunCommand",mode,root);
            return 0;
        }
        if(game=="PLATONICA-SPACE") {
            Type type=asm.GetType("Installer",true);
            string target=(string)Call(type,null,"ValidateRoot",root);
            Call(type,null,mode=="/install"?"Install":"Restore",target);return 0;
        }
        // Original CLI entry points retain the original payload, build checks,
        // transaction/backups and error exit code. No GUI is shown here.
        string command=game=="Glow-Box"?mode.Replace('/','-').Insert(0,"-"):mode;
        string[] args=new[]{command,root};
        string log=null;
        if(game=="Sign-Broken-Kether") {log=Path.Combine(Path.GetDirectoryName(file),"backend.log");args=new[]{command,root,log};}
        Environment.ExitCode=0;
        object result=asm.EntryPoint.Invoke(null,new object[]{args});
        int code=result is int?(int)result:Environment.ExitCode;
        if(code!=0 && log!=null&&File.Exists(log))Console.Error.WriteLine(File.ReadAllText(log));
        return code;
    }
}

internal static class ExplorerFolderPicker
{
    [ComImport,Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class FileOpenDialog {}
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
        void BindToHandler(IntPtr context,ref Guid handler,ref Guid iid,out IntPtr result);
        void GetParent(out IShellItem parent);
        void GetDisplayName(uint kind,out IntPtr name);
        void GetAttributes(uint mask,out uint attributes);
        void Compare(IShellItem other,uint hint,out int order);
    }
    [ComImport,Guid("D57C7288-D4AD-4768-BE02-9D969532D960"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOpenDialog {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(uint count,IntPtr types);
        void SetFileTypeIndex(uint index);
        void GetFileTypeIndex(out uint index);
        void Advise(IntPtr events,out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void SetDefaultFolder(IShellItem folder);
        void SetFolder(IShellItem folder);
        void GetFolder(out IShellItem folder);
        void GetCurrentSelection(out IShellItem item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void GetResult(out IShellItem item);
    }
    internal static string Pick(IWin32Window owner,string exe)
    {
        var dialog=(IFileOpenDialog)new FileOpenDialog();
        try {
            uint options;dialog.GetOptions(out options);
            dialog.SetOptions(options|0x20|0x40|0x800); // folders, filesystem, existing paths
            dialog.SetTitle(exe+"가 있는 게임 폴더를 선택하세요");
            dialog.SetOkButtonLabel("이 폴더 선택");
            int result=dialog.Show(owner.Handle);
            if(result==unchecked((int)0x800704C7))return null;
            Marshal.ThrowExceptionForHR(result);
            IShellItem item;dialog.GetResult(out item);
            try {IntPtr text;item.GetDisplayName(0x80058000,out text);try{return Marshal.PtrToStringUni(text);}finally{Marshal.FreeCoTaskMem(text);}}
            finally{Marshal.FinalReleaseComObject(item);}
        }finally{Marshal.FinalReleaseComObject(dialog);}
    }
}

internal sealed class PatchButton:Button
{
    internal Color Fill=Color.FromArgb(235,239,234),Ink=Color.FromArgb(20,29,35);
    internal bool Quiet;
    internal bool AlignLeft,Arrow;
    internal PatchButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;Cursor=Cursors.Hand;}
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.Clear(Quiet?Parent.BackColor:Fill);
        var bounds=ClientRectangle;int inset=Quiet?0:(int)Math.Round(16*Font.Size/14F);
        if(AlignLeft){bounds.X+=inset;bounds.Width-=inset+(Arrow?40:0);}
        TextRenderer.DrawText(e.Graphics,Text,Font,bounds,Enabled?Ink:Color.Gray,(AlignLeft?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter)|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        if(Arrow)TextRenderer.DrawText(e.Graphics,"→",Font,new Rectangle(Width-40,0,24,Height),Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
    }
}
internal sealed class PathBox:TextBox
{
    internal string Hint="설치 위치 폴더를 지정해주세요";
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,string l);
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SendMessage(Handle,0x1501,(IntPtr)1,Hint);}
}
internal sealed class PatchWindow:Form
{
    readonly float scale;
    readonly Color background=Color.FromArgb(17,28,36),ink=Color.FromArgb(236,238,234),muted=Color.FromArgb(146,155,162);
    readonly PathBox path=new PathBox();
    readonly PatchButton install=new PatchButton(),restore=new PatchButton(),find=new PatchButton(),minimize=new PatchButton(),close=new PatchButton();
    readonly LinkLabel store=new LinkLabel();

    readonly Panel pathPanel=new Panel();
    readonly Image capsule;
    readonly System.Windows.Forms.Timer glowTimer=new System.Windows.Forms.Timer();
    readonly Stopwatch glowClock=new Stopwatch();
    readonly ToolTip toolTip=new ToolTip();
    float glow,glowStart,glowEnd;
    bool busy,recognized,preview;
    int revision;
    string recognizedPath,status="",lastError="";
    double progress;
    Color accent;
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    internal PatchWindow(float dpi)
    {
        scale=dpi;AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
        MaximizeBox=false;MinimizeBox=true;StartPosition=FormStartPosition.CenterScreen;
        Text=ModernInstaller.Get("kr").Replace("\n"," ")+" 한국어 패치 "+ModernInstaller.Get("version");
        ClientSize=new Size(Px(650),Px(480));BackColor=background;ForeColor=ink;
        SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
        Font=F(12,FontStyle.Regular);
        using(var s=ModernInstaller.Resource("InstallerIcon"))Icon=new Icon(s);
        using(var s=ModernInstaller.Resource("InstallerLogo"))using(var src=Image.FromStream(s))capsule=new Bitmap(src);
        accent=ColorTranslator.FromHtml("#"+ModernInstaller.Get("color"));
        Configure(install,"한국어 패치 설치",34,256,300,48,14,false);install.TabIndex=0;install.AlignLeft=true;install.Arrow=true;install.Font=F(14,FontStyle.Bold);
        pathPanel.BackColor=Color.FromArgb(57,73,84);pathPanel.SetBounds(Px(34),Px(314),Px(300),Px(42));
        var inputSurface=new Panel {BackColor=background,Left=Px(1),Top=Px(1),Width=Px(247),Height=Px(40)};
        path.BorderStyle=BorderStyle.None;path.BackColor=background;path.ForeColor=ink;path.Font=F(11,FontStyle.Regular);path.AutoSize=true;path.Width=Px(230);path.Left=Px(8);path.TabIndex=1;path.AccessibleName="설치 위치 폴더";
        // Native single-line edits choose their own height from the font/DPI.
        // Center that actual height, including when the HWND is first created.
        Action centerPath=delegate{path.Top=Math.Max(0,(inputSurface.ClientSize.Height-path.Height)/2);};
        inputSurface.SizeChanged+=delegate{centerPath();};path.SizeChanged+=delegate{centerPath();};path.HandleCreated+=delegate{centerPath();};centerPath();
        inputSurface.Controls.Add(path);pathPanel.Controls.Add(inputSurface);
        find.Text="찾기";find.Fill=Color.FromArgb(38,54,66);find.Ink=ink;find.Font=F(12,FontStyle.Regular);find.SetBounds(Px(248),0,Px(52),Px(42));find.TabIndex=2;pathPanel.Controls.Add(find);Controls.Add(pathPanel);
        Configure(restore,"원본으로 돌아가기",34,362,136,32,12,true);restore.TabIndex=3;restore.AlignLeft=true;
        store.Text=(ModernInstaller.Get("repo")=="U-TSU-TSU-TSU"?"UTSUTSUTSU":ModernInstaller.Get("original"))+" · Steam 상점 ↗";store.Font=F(11,FontStyle.Regular);store.LinkColor=ink;store.ActiveLinkColor=accent;store.VisitedLinkColor=ink;store.LinkBehavior=LinkBehavior.HoverUnderline;store.TextAlign=ContentAlignment.TopCenter;
        store.SetBounds(Px(393),Px(380),Px(206),Px(42));store.TabIndex=4;Controls.Add(store);
        Configure(minimize,"−",562,14,32,32,18,true);minimize.AccessibleName="최소화";minimize.TabIndex=5;
        Configure(close,"×",598,14,32,32,18,true);close.AccessibleName="닫기";close.TabIndex=6;
        minimize.Click+=delegate{WindowState=FormWindowState.Minimized;};close.Click+=delegate{Close();};
        store.LinkClicked+=delegate{try{Process.Start(new ProcessStartInfo("https://store.steampowered.com/app/"+ModernInstaller.Get("app")+"/"){UseShellExecute=true});}catch{SetStatus("Steam 상점 페이지를 열지 못했습니다.",false);}};
        path.TextChanged+=delegate{revision++;recognized=false;recognizedPath=null;find.Text=string.IsNullOrWhiteSpace(path.Text)?"찾기":"검사";progress=0;SetStatus("",false);SetGlow(0,false);};
        find.Click+=async delegate{await FindOrCheck();};
        path.KeyDown+=async delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await FindOrCheck();}};
        install.Click+=async delegate{await Run(false);};restore.Click+=async delegate{await Run(true);};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;SetStatus("작업을 마칠 때까지 잠시 기다려 주세요.",false);}};
        glowTimer.Interval=16;glowTimer.Tick+=delegate{float t=Math.Min(1F,(float)glowClock.Elapsed.TotalSeconds/2.2F);float smooth=t*t*(3-2*t);glow=glowStart+(glowEnd-glowStart)*smooth;Invalidate();if(t>=1)glowTimer.Stop();};
        MouseDown+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left&&e.Y<Px(78)){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};
        MouseDoubleClick+=delegate(object sender,MouseEventArgs e){if(e.Y>=Px(420)&&lastError!="")MessageBox.Show(this,lastError,"작업 안내",MessageBoxButtons.OK,MessageBoxIcon.Information);};
        Shown+=async delegate{if(!preview)await Detect();};
    }
    int Px(float v){return (int)Math.Round(v*scale);}
    Font F(float px,FontStyle style){return new Font("Segoe UI",px*scale,style,GraphicsUnit.Pixel);}
    void Configure(PatchButton button,string text,int x,int y,int w,int h,int font,bool quiet){button.Text=text;button.Font=F(font,FontStyle.Regular);button.SetBounds(Px(x),Px(y),Px(w),Px(h));button.Quiet=quiet;if(quiet)button.Ink=muted;Controls.Add(button);}
    void SetStatus(string text,bool error){status=text;lastError=error?text:"";Invalidate();}
    void SetGlow(float target,bool animate){glowTimer.Stop();if(!animate){glow=target;Invalidate();return;}glowStart=glow;glowEnd=target;glowClock.Restart();glowTimer.Start();}
    void SetBusy(bool value){busy=value;path.Enabled=find.Enabled=install.Enabled=restore.Enabled=!value;}
    async Task FindOrCheck()
    {
        if(busy)return;
        if(string.IsNullOrWhiteSpace(path.Text)) {
            try {string selected=ExplorerFolderPicker.Pick(this,ModernInstaller.Get("exe"));if(selected!=null)path.Text=selected;}
            catch(Exception e){SetStatus("폴더 선택 창을 열지 못했습니다.",true);MessageBox.Show(this,e.Message,"폴더 선택",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            return;
        }
        string candidate=path.Text;int request=revision;SetBusy(true);progress=.35;SetStatus("파일 경로를 확인하고 있습니다.",false);
        try {
            string root=await Task.Run(()=>ModernInstaller.Recognize(candidate));
            bool installed=await Task.Run(()=>ModernInstaller.IsInstalled(root));
            if(request!=revision)return;
            recognized=true;recognizedPath=root;progress=1;SetStatus("파일 경로를 인식했습니다",false);SetGlow(installed?1:0,false);
        }catch{recognized=false;progress=0;SetStatus("경로를 다시 설정해주세요",true);}finally{SetBusy(false);}
    }
    async Task Run(bool recovering)
    {
        if(busy)return;
        if(!recognized||recognizedPath==null){SetStatus("경로를 다시 설정해주세요",true);return;}
        string root=recognizedPath;SetBusy(true);progress=.1;SetStatus(recovering?"원본을 복구하고 있습니다.":"한국어 패치를 설치하고 있습니다.",false);
        try {
            await Task.Run(()=>ModernInstaller.RunBackend(root,recovering?"/restore":"/install",delegate(string message){
                if(!IsDisposed)BeginInvoke((Action)delegate{progress=Math.Min(.9,progress+.03);SetStatus(recovering?"원본을 복구하고 있습니다.":"패치 파일을 적용하고 있습니다.",false);});
            }));
            progress=1;SetStatus(recovering?"원본 복구가 완료되었습니다.":"한국어 패치 설치가 완료되었습니다.",false);SetGlow(recovering?0:1,true);
        }catch(Exception e){progress=0;lastError=ModernInstaller.Unwrap(e).Message;status="작업을 완료하지 못했습니다.";Invalidate();MessageBox.Show(this,lastError,"작업 안내",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally{SetBusy(false);}
    }
    async Task Detect()
    {
        string guessed=await Task.Run(()=>Guess());
        if(!IsDisposed&&path.Text.Length==0&&guessed!=null){path.Text=guessed;await FindOrCheck();}
    }
    string Guess()
    {
        try {
            var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam"})foreach(string value in new[]{"SteamPath","InstallPath"}){var p=Microsoft.Win32.Registry.GetValue(key,value,null) as string;if(!string.IsNullOrEmpty(p))roots.Add(p);}
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
            var libraries=new HashSet<string>(roots,StringComparer.OrdinalIgnoreCase);
            foreach(var p in roots){string v=Path.Combine(p,@"steamapps\libraryfolders.vdf");if(!File.Exists(v))continue;foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(v),"\"path\"\\s+\"([^\"]+)\""))libraries.Add(m.Groups[1].Value.Replace(@"\\",@"\"));}
            foreach(var p in libraries){string manifest=Path.Combine(p,"steamapps","appmanifest_"+ModernInstaller.Get("app")+".acf");if(!File.Exists(manifest))continue;var m=System.Text.RegularExpressions.Regex.Match(File.ReadAllText(manifest),"\"installdir\"\\s+\"([^\"]+)\"");if(!m.Success)continue;string dir=Path.Combine(p,"steamapps","common",m.Groups[1].Value);if(File.Exists(Path.Combine(dir,ModernInstaller.Get("exe"))))return dir;}
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        return null;
    }
    void DrawText(Graphics g,string value,float x,float y,float w,float h,float size,Color color,FontStyle style)
    {
        using(var font=F(size,style))TextRenderer.DrawText(g,value,font,new Rectangle(Px(x),Px(y),Px(w),Px(h)),color,TextFormatFlags.Left|TextFormatFlags.Top|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
    }
    void DrawSpacedText(Graphics g,string value,float x,float y,float size,float spacing,Color color,FontStyle style)
    {
        using(var font=F(size,style)){
            int left=Px(x);
            foreach(char c in value){string s=c.ToString();TextRenderer.DrawText(g,s,font,new Point(left,Px(y)),color,TextFormatFlags.NoPadding);left+=TextRenderer.MeasureText(g,s,font,Size.Empty,TextFormatFlags.NoPadding).Width+Px(spacing);}
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        // Only the outside glow changes; the source capsule pixels are untouched.
        if(glow>.001F){for(int n=36;n>=1;n--){int alpha=(int)(glow*1.7*(1-n/40F));using(var b=new SolidBrush(Color.FromArgb(alpha,accent)))g.FillRectangle(b,Px(403-n),Px(83-n),Px(186+2*n),Px(279+2*n));}}
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(capsule,new Rectangle(Px(403),Px(83),Px(186),Px(279)));
        DrawSpacedText(g,"KOREAN PATCH / "+ModernInstaller.Get("version"),34,28,11,2,ink,FontStyle.Bold);
        DrawSpacedText(g,"LOCALIZATION BY ETASHI",34,49,10,1,muted,FontStyle.Regular);
        string[] titleLines=ModernInstaller.Get("kr").Split('\n');
        for(int i=0;i<titleLines.Length;i++)DrawText(g,titleLines[i],34,94+55*i,310,55,40,ink,FontStyle.Bold);
        using(var track=new SolidBrush(Color.FromArgb(59,74,84)))g.FillRectangle(track,Px(34),Px(406),Px(300),Math.Max(2,Px(3)));
        using(var fill=new SolidBrush(accent))g.FillRectangle(fill,Px(34),Px(406),Px((float)(300*progress)),Math.Max(2,Px(3)));
        DrawText(g,status,34,422,300,42,12,lastError==""?muted:Color.FromArgb(255,165,158),FontStyle.Regular);
    }
    internal void PreparePreview(string state)
    {
        preview=true;
        if(state!="empty"){path.Text=@"D:\Steam\steamapps\common\"+ModernInstaller.Get("original");find.Text="검사";}
        if(state=="recognized"){progress=1;status="파일 경로를 인식했습니다";}
        if(state=="installed"){progress=1;status="한국어 패치 설치가 완료되었습니다.";glow=1;}
        if(state=="failed"){status="경로를 다시 설정해주세요";lastError=status;}
    }
    internal void WriteLayout(string file)
    {
        var items=new List<object>();Collect(this,items,Point.Empty);
        File.WriteAllText(file,new JavaScriptSerializer().Serialize(new{width=Width,height=Height,scale=scale,controls=items}),new UTF8Encoding(false));
    }
    internal void DrawPreviewChildren(Control parent,Graphics canvas,Point origin)
    {
        foreach(Control c in parent.Controls){
            Point p=new Point(origin.X+c.Left,origin.Y+c.Top);IntPtr handle=c.Handle;
            using(var image=new Bitmap(c.Width,c.Height)){c.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));canvas.DrawImageUnscaled(image,p);}
            DrawPreviewChildren(c,canvas,p);
        }
    }
    void Collect(Control parent,List<object> items,Point origin){foreach(Control c in parent.Controls){Point p=new Point(origin.X+c.Left,origin.Y+c.Top);items.Add(new{type=c.GetType().Name,text=c is TextBox?"path":c.Text,x=p.X,y=p.Y,width=c.Width,height=c.Height});Collect(c,items,p);}}
    protected override void Dispose(bool disposing){if(disposing){glowTimer.Dispose();toolTip.Dispose();capsule.Dispose();}base.Dispose(disposing);}
}
