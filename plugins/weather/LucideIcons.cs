// Icons from Lucide (https://lucide.dev), ISC licence; see LICENSE-lucide.txt. Generated from lucide-static 1.91.0:
// each icon is its SVG elements as WPF path data on a 24 x 24 grid, with the palette role each part takes.
namespace GlassLedge.Plugins.Weather;

/// <summary>What colour an icon part takes.</summary>
internal enum IconRole { Sun, Moon, Cloud, Rain, Snow, Bolt, Fog, Mono }

/// <summary>The Lucide icons the pane uses, by name.</summary>
internal static class LucideIcons
{
    internal static readonly IReadOnlyDictionary<string, (IconRole Role, string Data)[]> All = new Dictionary<string, (IconRole, string)[]>
    {
        ["sun"] =
        [
            (IconRole.Sun, "M8.0,12.0 A4.0,4.0 0 1 1 16.0,12.0 A4.0,4.0 0 1 1 8.0,12.0 Z"),
            (IconRole.Sun, "M12 2v2"),
            (IconRole.Sun, "M12 20v2"),
            (IconRole.Sun, "m4.93 4.93 1.41 1.41"),
            (IconRole.Sun, "m17.66 17.66 1.41 1.41"),
            (IconRole.Sun, "M2 12h2"),
            (IconRole.Sun, "M20 12h2"),
            (IconRole.Sun, "m6.34 17.66-1.41 1.41"),
            (IconRole.Sun, "m19.07 4.93-1.41 1.41"),
        ],
        ["moon"] =
        [
            (IconRole.Moon, "M20.985 12.486a9 9 0 1 1-9.473-9.472c.405-.022.617.46.402.803a6 6 0 0 0 8.268 8.268c.344-.215.825-.004.803.401"),
        ],
        ["cloud-sun"] =
        [
            (IconRole.Sun, "M12 2v2"),
            (IconRole.Sun, "m4.93 4.93 1.41 1.41"),
            (IconRole.Sun, "M20 12h2"),
            (IconRole.Sun, "m19.07 4.93-1.41 1.41"),
            (IconRole.Sun, "M15.947 12.65a4 4 0 0 0-5.925-4.128"),
            (IconRole.Cloud, "M13 22H7a5 5 0 1 1 4.9-6H13a3 3 0 0 1 0 6"),
        ],
        ["cloud-moon"] =
        [
            (IconRole.Cloud, "M13 16a3 3 0 0 1 0 6H7a5 5 0 1 1 4.9-6z"),
            (IconRole.Moon, "M18.376 14.512a6 6 0 0 0 3.461-4.127c.148-.625-.659-.97-1.248-.714a4 4 0 0 1-5.259-5.26c.255-.589-.09-1.395-.716-1.248a6 6 0 0 0-4.594 5.36"),
        ],
        ["cloud"] =
        [
            (IconRole.Cloud, "M17.5 19H9a7 7 0 1 1 6.71-9h1.79a4.5 4.5 0 1 1 0 9"),
        ],
        ["cloudy"] =
        [
            (IconRole.Cloud, "M17.5 12a1 1 0 1 1 0 9H9.006a7 7 0 1 1 6.702-9z"),
            (IconRole.Cloud, "M21.832 9A3 3 0 0 0 19 7h-2.207a5.5 5.5 0 0 0-10.72.61"),
        ],
        ["cloud-drizzle"] =
        [
            (IconRole.Cloud, "M4 14.899A7 7 0 1 1 15.71 8h1.79a4.5 4.5 0 0 1 2.5 8.242"),
            (IconRole.Rain, "M8 19v1"),
            (IconRole.Rain, "M8 14v1"),
            (IconRole.Rain, "M16 19v1"),
            (IconRole.Rain, "M16 14v1"),
            (IconRole.Rain, "M12 21v1"),
            (IconRole.Rain, "M12 16v1"),
        ],
        ["cloud-rain"] =
        [
            (IconRole.Cloud, "M4 14.899A7 7 0 1 1 15.71 8h1.79a4.5 4.5 0 0 1 2.5 8.242"),
            (IconRole.Rain, "M16 14v6"),
            (IconRole.Rain, "M8 14v6"),
            (IconRole.Rain, "M12 16v6"),
        ],
        ["cloud-snow"] =
        [
            (IconRole.Cloud, "M4 14.899A7 7 0 1 1 15.71 8h1.79a4.5 4.5 0 0 1 2.5 8.242"),
            (IconRole.Snow, "M8 15h.01"),
            (IconRole.Snow, "M8 19h.01"),
            (IconRole.Snow, "M12 17h.01"),
            (IconRole.Snow, "M12 21h.01"),
            (IconRole.Snow, "M16 15h.01"),
            (IconRole.Snow, "M16 19h.01"),
        ],
        ["cloud-lightning"] =
        [
            (IconRole.Cloud, "M6 16.326A7 7 0 1 1 15.71 8h1.79a4.5 4.5 0 0 1 .5 8.973"),
            (IconRole.Bolt, "m13 12-3 5h4l-3 5"),
        ],
        ["cloud-fog"] =
        [
            (IconRole.Cloud, "M4 14.899A7 7 0 1 1 15.71 8h1.79a4.5 4.5 0 0 1 2.5 8.242"),
            (IconRole.Fog, "M16 17H7"),
            (IconRole.Fog, "M17 21H9"),
        ],
        ["wind"] =
        [
            (IconRole.Mono, "M12.8 19.6A2 2 0 1 0 14 16H2"),
            (IconRole.Mono, "M17.5 8a2.5 2.5 0 1 1 2 4H2"),
            (IconRole.Mono, "M9.8 4.4A2 2 0 1 1 11 8H2"),
        ],
        ["droplets"] =
        [
            (IconRole.Mono, "M7 16.3c2.2 0 4-1.83 4-4.05 0-1.16-.57-2.26-1.71-3.19S7.29 6.75 7 5.3c-.29 1.45-1.14 2.84-2.29 3.76S3 11.1 3 12.25c0 2.22 1.8 4.05 4 4.05"),
            (IconRole.Mono, "M12.56 6.6A11 11 0 0 0 14 3.02c.5 2.5 2 4.9 4 6.5s3 3.5 3 5.5a6.98 6.98 0 0 1-11.91 4.97"),
        ],
        ["umbrella"] =
        [
            (IconRole.Mono, "M12 13v7a2 2 0 0 0 4 0"),
            (IconRole.Mono, "M12 2v2"),
            (IconRole.Mono, "M20.992 13a1 1 0 0 0 .97-1.274 10.284 10.284 0 0 0-19.923 0A1 1 0 0 0 3 13z"),
        ],
        ["sunrise"] =
        [
            (IconRole.Mono, "M12 3v6"),
            (IconRole.Mono, "M16 17a4 4 0 0 0-8 0"),
            (IconRole.Mono, "m19.07 9.93-1.41 1.41"),
            (IconRole.Mono, "M2 17h2"),
            (IconRole.Mono, "M20 17h2"),
            (IconRole.Mono, "M22 21H2"),
            (IconRole.Mono, "m4.93 9.93 1.41 1.41"),
            (IconRole.Mono, "m9 6 3-3 3 3"),
        ],
        ["sunset"] =
        [
            (IconRole.Mono, "M12 9V3"),
            (IconRole.Mono, "m15 6-3 3-3-3"),
            (IconRole.Mono, "M16 17a4 4 0 0 0-8 0"),
            (IconRole.Mono, "m19.07 9.93-1.41 1.41"),
            (IconRole.Mono, "M2 17h2"),
            (IconRole.Mono, "M20 17h2"),
            (IconRole.Mono, "M22 21H2"),
            (IconRole.Mono, "m4.93 9.93 1.41 1.41"),
        ],
        ["thermometer"] =
        [
            (IconRole.Mono, "M14 4v10.54a4 4 0 1 1-4 0V4a2 2 0 0 1 4 0"),
        ],
        ["map-pin"] =
        [
            (IconRole.Mono, "M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0"),
            (IconRole.Mono, "M9.0,10.0 A3.0,3.0 0 1 1 15.0,10.0 A3.0,3.0 0 1 1 9.0,10.0 Z"),
        ],
        ["refresh-cw"] =
        [
            (IconRole.Mono, "M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8"),
            (IconRole.Mono, "M21 3v5h-5"),
            (IconRole.Mono, "M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16"),
            (IconRole.Mono, "M8 16H3v5"),
        ],
    };
}
