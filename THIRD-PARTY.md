# Dependencies

The application links to separately distributed libraries. Their licenses apply to their respective components. See src/packages.lock.json for NuGet versions and the release notices directory for third-party notices and source coordinates.

- [MPXJ.Net](https://github.com/joniles/MPXJ.Net) and [MPXJ](https://github.com/joniles/mpxj), version 16.12.2, LGPL. MPXJ Java components are translated to .NET assemblies with IKVM. They can be replaced by rebuilding from the published sources. The corresponding Java source archive is [on Maven Central](https://repo.maven.apache.org/maven2/net/sf/mpxj/mpxj/16.12.2/mpxj-16.12.2-sources.jar).
- [IKVM](https://github.com/ikvmnet/ikvm), including OpenJDK components. See bundled license and notices.
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), [WPF UI](https://github.com/lepoco/wpfui), [EF Core](https://github.com/dotnet/efcore) and [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw).
- [.NET Desktop Runtime](https://github.com/dotnet/runtime) is installed separately.


