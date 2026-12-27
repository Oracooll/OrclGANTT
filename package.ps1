# Run in PowerShell 7 after building. Pass -BuildDir for a separate output folder.
param([string]$BuildDir='dist')
$ErrorActionPreference='Stop'
$version=([xml](Get-Content src/OrclGANTT.csproj -Raw)).Project.PropertyGroup.Version
if((Get-Item "$BuildDir/OrclGANTT.dll").VersionInfo.ProductVersion.Split("+")[0] -ne $version){throw "Build version differs from the project."}
$target=Join-Path $PWD ("package/"+[guid]::NewGuid().ToString("N"))
$notice=Join-Path $target 'notices'
New-Item -ItemType Directory -Force $notice | Out-Null
Get-ChildItem $BuildDir -File | Where-Object Extension -in '.dll','.json','.exe' | Copy-Item -Destination $target
foreach($path in 'ikvm/win-x64','runtimes/win-x64','runtimes/win'){
    $dest=Join-Path $target $path
    New-Item -ItemType Directory -Force $dest | Out-Null
    Copy-Item "$BuildDir/$path/*" $dest -Recurse
}
Copy-Item README.md,THIRD-PARTY.md $target
New-Item -ItemType Directory "$target/docs" | Out-Null
Copy-Item docs/Roadmap-bg.md,docs/Project-2007-bg.md,docs/schedule.png,docs/bulgarian.png "$target/docs"
$packages=(Get-Content src/packages.lock.json -Raw | ConvertFrom-Json -AsHashtable).dependencies.'net10.0-windows7.0'
foreach($id in $packages.Keys){
    $v=$packages[$id].resolved
    $path=Join-Path $HOME ".nuget/packages/$id/$v"
    $spec=Get-ChildItem $path -Filter *.nuspec | Select-Object -First 1
    if(!$spec){continue}
    $xml=([xml](Get-Content -LiteralPath $spec.FullName -Raw)).package.metadata
    "https://www.nuget.org/packages/$id/$v  $($xml.authors)  $($xml.license.InnerText)  $($xml.repository.url)" | Add-Content "$notice/nuget.txt"
    foreach($item in Get-ChildItem $path -File | Where-Object Name -Match '^(license|notice|third-party|thirdparty|copying)'){
        Copy-Item -LiteralPath $item.FullName -Destination "$notice/$id-$($item.Name)"
    }
}
$cache=Get-Content src/obj/Release/net10.0-windows/OrclGANTT.maven.cache -Raw
$seen=@{}
foreach($m in [regex]::Matches($cache,'"groupId":"([^"]+)","artifactId":"([^"]+)","classifier":"","extension":"jar","version":"([^"]+)"')){
    $group=$m.Groups[1].Value.Replace('.','/')
    $id=$m.Groups[2].Value
    $v=$m.Groups[3].Value
    $key="$group/$id/$v/$id-$v"
    if($seen.ContainsKey($key)){continue}
    $seen[$key]=$true
    $file=Join-Path $HOME ".m2/repository/$key.jar"
    if(!(Test-Path $file)){continue}
    "https://repo.maven.apache.org/maven2/$key.pom  https://repo.maven.apache.org/maven2/$key-sources.jar" | Add-Content "$notice/maven.txt"
    $jar=[IO.Compression.ZipFile]::OpenRead($file)
    try{
        foreach($entry in $jar.Entries | Where-Object FullName -Match '^(META-INF/)?(license|notice|copying|dependencies)(\.(txt|md))?$'){
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,"$notice/$id-$($entry.Name).txt",$true)
        }
    }finally{$jar.Dispose()}
}
$out=Join-Path $PWD "OrclGANTT-$version-win-x64.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($target,$out)
Get-FileHash $out -Algorithm SHA256
