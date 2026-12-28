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
    internal const string VersionText="1.0.16";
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
            if(MessageBox.Show(this,L.T("Download and switch to ","Изтегляне и преминаване към ")+v+"?\n"+Repo,L.Tr("Updates"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            if(!Installed(v))
            {
                string name=$"OrclGANTT-{v}-win-x64.zip";
                var asset=root.GetProperty("assets").EnumerateArray().Single(a=>a.GetProperty("name").GetString()==name);
                var digest=asset.GetProperty("digest").GetString()??throw new InvalidDataException();
                string url=Repo+"/releases/download/v"+v+"/"+name;
                if(asset.GetProperty("browser_download_url").GetString()!=url)throw new InvalidDataException();
                Directory.CreateDirectory(Releases);
                string temp=Path.Combine(Releases,Guid.NewGuid().ToString("N"));
                try
                {
                    Status.Text=L.T("Downloading ","Изтегляне ")+v;
                    await using(var stream=await Client.GetStreamAsync(url))
                    await using(var dest=File.Create(temp))await stream.CopyToAsync(dest);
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
        Directory.Move(staging,output);
    }
}
