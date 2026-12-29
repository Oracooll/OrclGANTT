using System.Windows;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Security.Cryptography;
namespace OrclGANTT;
public partial class MainWindow
{
    internal const string VersionText="1.0.101";
    const string Repo="https://github.com/Oracooll/OrclGANTT";
    static string Releases=>Path.Combine(L.Home,"Releases");
    static string Active=>Path.Combine(L.Home,"active.txt");
    static string Folder(Version v)=>Path.Combine(Releases,v.ToString());
    static readonly HttpClient Client=new(){Timeout=TimeSpan.FromMinutes(10)};
    static bool Installed(Version v)=>File.Exists(Path.Combine(Folder(v),"OrclGANTT.exe"))&&File.Exists(Path.Combine(Folder(v),"OrclGANTT.dll"));
    internal static bool Forward()
    {
        if(!File.Exists(Active)||!Version.TryParse(File.ReadAllText(Active).Trim(),out var v)||!Installed(v)||v==Version.Parse(VersionText))return false;
        Launch(v);return true;
    }
    static void Launch(Version v)=>Process.Start(new ProcessStartInfo(Path.Combine(Folder(v),"OrclGANTT.exe"),"--selected"){UseShellExecute=false,WorkingDirectory=Folder(v)});
    void Switch(Version v)
    {
        if(!Discard())return;
        if(!Installed(v))throw new IOException(L.T("Missing installation.","Липсва инсталация."));
        Launch(v);File.WriteAllText(Active,v.ToString());saved=Plan.Current;Close();
    }
    void About()=>MessageBox.Show(this,"OrclGANTT "+VersionText+"   •   Windows x64\n.NET 10   •   WPF   •   SQLite   •   MPXJ.Net\n"+Repo,L.Tr("About"));
    void Previous()
    {
        Directory.CreateDirectory(Releases);
        var list=Directory.GetDirectories(Releases).Select(Path.GetFileName).Where(x=>Version.TryParse(x,out var v)&&Installed(v)).Cast<string>().ToArray();
        var f=new Form(this,"Previous versions");
        f.Hint(L.T("Select the original copy or an installed release. Reopen the original launcher to use the original copy.","Изберете първоначалното копие или инсталирана версия. За първоначалното копие стартирайте отново оригиналния файл."));
        var pick=f.Pick("OrclGANTT",L.Tr("Default"),[L.Tr("Default"),..list]);
        f.ShowForm(()=>{var choice=(string)pick.SelectedValue;File.WriteAllText(Active,Version.TryParse(choice,out var v)?v.ToString():"");});
    }
    internal static string ReleaseDescription(JsonElement root)
    {
        string? text=root.TryGetProperty("body",out var body)&&body.ValueKind==JsonValueKind.String?body.GetString()?.Trim():null;
        if(string.IsNullOrEmpty(text))return L.T("No release notes were provided.","Няма описание за тази версия.");
        if(text.Length<=6000)return text;
        int end=char.IsHighSurrogate(text[5999])?5999:6000;
        return text[..end]+L.T("\n… See GitHub for the complete notes.","\n… Пълното описание е в GitHub.");
    }
    internal static (string Url,string Hash,long Size) ReleaseAsset(JsonElement root,Version version)
    {
        string name=$"OrclGANTT-{version}-win-x64.zip";
        string url=Repo+"/releases/download/v"+version+"/"+name;
        var asset=root.GetProperty("assets").EnumerateArray().Single(a=>a.GetProperty("name").GetString()==name);
        var digest=asset.GetProperty("digest").GetString();
        long size=asset.GetProperty("size").GetInt64();
        if(size<=0||asset.GetProperty("browser_download_url").GetString()!=url||digest==null||
            !digest.StartsWith("sha256:",StringComparison.Ordinal)||digest.Length!=71||!digest.Skip(7).All(Uri.IsHexDigit))
            throw new InvalidDataException(L.T("Invalid release package.","Невалиден пакет за обновяване."));
        return (url,digest,size);
    }
    internal Form UpdateForm(Version version,long size,string description)
    {
        var f=new Form(this,"Updates"){Width=Math.Min(620,SystemParameters.WorkArea.Width*.92)};
        f.Hint(L.T("Installed","Инсталирана")+"   "+VersionText+"     →     "+L.T("Available","Налична")+"   "+version+
            $"     ·     {size/1048576d:0.0} MiB");
        f.Add(new System.Windows.Controls.TextBox{Text=description,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto,Padding=new Thickness(10),
            Height=Math.Min(235,SystemParameters.WorkArea.Height*.36)});
        f.Hint(Repo);
        f.Buttons((L.Tr("Cancel"),f.Close),(L.T("Update to ","Обнови до ")+version,()=>f.DialogResult=true));
        f.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;f.Close();}};
        return f;
    }
    async void UpdateCheck()
    {
        if(busy)return;
        try
        {
            busy=true;Status.Text=L.T("Checking GitHub Releases…","Проверка в GitHub Releases…");
            using var request=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/Oracooll/OrclGANTT/releases/latest");
            request.Headers.UserAgent.ParseAdd("OrclGANTT/"+VersionText);
            using var response=await Client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var data=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root=data.RootElement;var v=Version.Parse(root.GetProperty("tag_name").GetString()!.TrimStart('v'));
            if(v<=Version.Parse(VersionText)){MessageBox.Show(this,L.T("You have the latest version.","Използвате най-новата версия.")+" "+VersionText);return;}
            var (url,digest,size)=ReleaseAsset(root,v);
            if(UpdateForm(v,size,ReleaseDescription(root)).ShowDialog()!=true)return;
            if(!Installed(v))
            {
                Directory.CreateDirectory(Releases);
                string temp=Path.Combine(Releases,Guid.NewGuid().ToString("N"));
                try
                {
                    Status.Text=L.T("Downloading ","Изтегляне ")+v;
                    await using(var stream=await Client.GetStreamAsync(url))
                    await using(var dest=File.Create(temp)){
                        await stream.CopyToAsync(dest);
                        if(dest.Length!=size)throw new InvalidDataException(L.T("Unexpected download size.","Неочакван размер на изтегления файл."));
                    }
                    await System.Threading.Tasks.Task.Run(()=>Unpack(temp,digest,Folder(v)));
                }
                finally{if(File.Exists(temp))File.Delete(temp);}
            }
            busy=false;Switch(v);
        }catch(Exception e){Error(e);}
        finally{busy=false;UpdateCaption();}
    }
    internal static void Unpack(string file,string digest,string output)
    {
        using var stream=File.OpenRead(file);
        if(!digest.Equals("sha256:"+Convert.ToHexString(SHA256.HashData(stream)),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(L.T("Download checksum mismatch.","Несъвпадение на контролната сума."));
        stream.Position=0;string staging=output+"-"+Guid.NewGuid().ToString("N");
        ZipFile.ExtractToDirectory(stream,staging);
        if(!File.Exists(Path.Combine(staging,"OrclGANTT.exe"))||!File.Exists(Path.Combine(staging,"OrclGANTT.dll")))throw new InvalidDataException();
        FinishInstall(staging,output,Directory.Move,System.Threading.Thread.Sleep);
    }
    internal static void FinishInstall(string staging,string output,Action<string,string> move,Action<int> wait)
    {
        int[] delays=[150,350,750,1500];
        for(int attempt=0;;attempt++){
            if(Directory.Exists(output)||File.Exists(output))
                throw new IOException(L.T("Installation folder already exists. Nothing was replaced.",
                    "Папката за инсталиране вече съществува. Нищо не е заменено."));
            try{move(staging,output);return;}
            catch(Exception e)when(e is UnauthorizedAccessException||e is IOException&&
                    (e.HResult&0xffff) is 5 or 32 or 33){
                if(attempt==delays.Length||!Directory.Exists(staging))
                    throw new IOException(L.T("Windows blocked the update. Close programs using the installation folder and retry. The current version is unchanged.",
                        "Windows блокира обновяването. Затворете програмите, които използват папката, и опитайте отново. Текущата версия е запазена."));
                wait(delays[attempt]);
            }
        }
    }
}
