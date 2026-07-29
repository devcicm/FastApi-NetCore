using System;

namespace FastApi_NetCore.Core.Performance
{
    public enum HardwareTier
    {
        Tiny = 0,
        Standard = 1,
        Performance = 2,
        Production = 3,
        Hyperscale = 4,
        Unknown = 99
    }

    public sealed class HardwarePerformanceProfile
    {
        public HardwareTier Tier { get; set; } = HardwareTier.Standard;
        public string Name { get; set; } = "Standard";
        public string Description { get; set; } = string.Empty;

        public long MemoryLimitBytes { get; set; } = 4L * 1024 * 1024 * 1024;
        public int MaxConnections { get; set; } = 1000;
        public int BufferPoolSlots { get; set; } = 64;
        public int BufferPoolMaxBufferSize { get; set; } = 1024 * 1024;
        public int Partitions { get; set; } = 2;
        public int ChannelCapacity { get; set; } = 2000;
        public int RequestQueueDepth { get; set; } = 500;
        public bool ForceJsonStreaming { get; set; } = false;
        public int BatchCommitSize { get; set; } = 50;
        public int MaxBatchSize { get; set; } = 10;
        public long TargetRps { get; set; } = 5000;
        public long MaxRps { get; set; } = 10000;
        public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(15);
        public TimeSpan KeepAliveTimeout { get; set; } = TimeSpan.FromSeconds(120);
        public int MaxPipelineDepth { get; set; } = 10;
        public bool EnableHttp2 { get; set; } = false;
        public string RecommendedServerEngine { get; set; } = "HttpListener";
        public bool SupportsKernelMode { get; set; } = false;
        public int GcLargeObjectThreshold { get; set; } = 85_000;

        public static HardwarePerformanceProfile Tiny { get; } = new()
        {
            Tier = HardwareTier.Tiny,
            Name = "TINY",
            Description = "2GB RAM, Celeron, Embedded - Maximum memory efficiency over performance",
            MemoryLimitBytes = 512L * 1024 * 1024,
            MaxConnections = 500,
            BufferPoolSlots = 16,
            BufferPoolMaxBufferSize = 32 * 1024,
            Partitions = 1,
            ChannelCapacity = 1000,
            RequestQueueDepth = 200,
            ForceJsonStreaming = true,
            BatchCommitSize = 20,
            MaxBatchSize = 5,
            TargetRps = 500,
            MaxRps = 1000,
            RequestTimeout = TimeSpan.FromSeconds(30),
            KeepAliveTimeout = TimeSpan.FromSeconds(60),
            MaxPipelineDepth = 5,
            EnableHttp2 = false,
            RecommendedServerEngine = "HttpListener",
            SupportsKernelMode = false,
            GcLargeObjectThreshold = 85_000
        };

        public static HardwarePerformanceProfile Standard { get; } = new()
        {
            Tier = HardwareTier.Standard,
            Name = "STANDARD",
            Description = "4GB RAM, Core i3/i5 - Balanced performance and memory",
            MemoryLimitBytes = 2L * 1024 * 1024 * 1024,
            MaxConnections = 2000,
            BufferPoolSlots = 64,
            BufferPoolMaxBufferSize = 128 * 1024,
            Partitions = 2,
            ChannelCapacity = 3000,
            RequestQueueDepth = 500,
            ForceJsonStreaming = false,
            BatchCommitSize = 50,
            MaxBatchSize = 10,
            TargetRps = 5000,
            MaxRps = 15000,
            RequestTimeout = TimeSpan.FromSeconds(15),
            KeepAliveTimeout = TimeSpan.FromSeconds(120),
            MaxPipelineDepth = 10,
            EnableHttp2 = false,
            RecommendedServerEngine = "HttpListener",
            SupportsKernelMode = false,
            GcLargeObjectThreshold = 85_000
        };

        public static HardwarePerformanceProfile Performance { get; } = new()
        {
            Tier = HardwareTier.Performance,
            Name = "PERFORMANCE",
            Description = "8GB RAM, Core i7/Xeon - High throughput with good memory headroom",
            MemoryLimitBytes = 4L * 1024 * 1024 * 1024,
            MaxConnections = 10000,
            BufferPoolSlots = 128,
            BufferPoolMaxBufferSize = 256 * 1024,
            Partitions = 4,
            ChannelCapacity = 10000,
            RequestQueueDepth = 2000,
            ForceJsonStreaming = false,
            BatchCommitSize = 200,
            MaxBatchSize = 25,
            TargetRps = 25000,
            MaxRps = 50000,
            RequestTimeout = TimeSpan.FromSeconds(10),
            KeepAliveTimeout = TimeSpan.FromSeconds(180),
            MaxPipelineDepth = 20,
            EnableHttp2 = true,
            RecommendedServerEngine = "Iocp",
            SupportsKernelMode = false,
            GcLargeObjectThreshold = 85_000
        };

        public static HardwarePerformanceProfile Production { get; } = new()
        {
            Tier = HardwareTier.Production,
            Name = "PRODUCTION",
            Description = "12-16GB RAM, Xeon/Epyc - Production workload with kernel-mode ready",
            MemoryLimitBytes = 8L * 1024 * 1024 * 1024,
            MaxConnections = 50000,
            BufferPoolSlots = 256,
            BufferPoolMaxBufferSize = 512 * 1024,
            Partitions = 8,
            ChannelCapacity = 25000,
            RequestQueueDepth = 5000,
            ForceJsonStreaming = false,
            BatchCommitSize = 500,
            MaxBatchSize = 50,
            TargetRps = 100000,
            MaxRps = 200000,
            RequestTimeout = TimeSpan.FromSeconds(5),
            KeepAliveTimeout = TimeSpan.FromSeconds(300),
            MaxPipelineDepth = 50,
            EnableHttp2 = true,
            RecommendedServerEngine = "Iocp",
            SupportsKernelMode = true,
            GcLargeObjectThreshold = 85_000
        };

        public static HardwarePerformanceProfile Hyperscale { get; } = new()
        {
            Tier = HardwareTier.Hyperscale,
            Name = "HYPERSCALE",
            Description = "32GB+ RAM, Multi-Xeon - Maximum performance for extreme workloads",
            MemoryLimitBytes = 16L * 1024 * 1024 * 1024,
            MaxConnections = 100000,
            BufferPoolSlots = 512,
            BufferPoolMaxBufferSize = 1024 * 1024,
            Partitions = 16,
            ChannelCapacity = 50000,
            RequestQueueDepth = 10000,
            ForceJsonStreaming = false,
            BatchCommitSize = 1000,
            MaxBatchSize = 100,
            TargetRps = 500000,
            MaxRps = 1000000,
            RequestTimeout = TimeSpan.FromSeconds(3),
            KeepAliveTimeout = TimeSpan.FromSeconds(600),
            MaxPipelineDepth = 100,
            EnableHttp2 = true,
            RecommendedServerEngine = "HttpSys",
            SupportsKernelMode = true,
            GcLargeObjectThreshold = 85_000
        };

        public static HardwarePerformanceProfile GetProfileForMemory(long availableMemoryBytes)
        {
            if (availableMemoryBytes < 2L * 1024 * 1024 * 1024)
                return Tiny;
            else if (availableMemoryBytes < 6L * 1024 * 1024 * 1024)
                return Standard;
            else if (availableMemoryBytes < 10L * 1024 * 1024 * 1024)
                return Performance;
            else if (availableMemoryBytes < 18L * 1024 * 1024 * 1024)
                return Production;
            else
                return Hyperscale;
        }

        public static HardwarePerformanceProfile AutoDetect()
        {
            var gcMemoryInfo = GC.GetGCMemoryInfo();
            var totalMemory = gcMemoryInfo.TotalAvailableMemoryBytes;

            var profile = GetProfileForMemory(totalMemory);

            Console.WriteLine($"[HARDWARE] Detected {totalMemory / (1024 * 1024 * 1024)}GB RAM, selected profile: {profile.Name}");

            return profile;
        }

        public override string ToString() =>
            $"{Name} ({Tier}) - {Description}";
    }

    public sealed class ServerEngineInfo
    {
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsKernelMode { get; set; }
        public bool IsRecommended { get; set; }
        public int MaxConnections { get; set; }
        public bool SupportsHttp2 { get; set; }
        public string PlatformRequirement { get; set; } = string.Empty;
        public string PerformanceNote { get; set; } = string.Empty;
    }

    public static class ServerEngines
    {
        public static ServerEngineInfo HttpSys { get; } = new()
        {
            Name = "HttpSys",
            DisplayName = "HTTP.SYS (Kernel-Mode)",
            Description = "Microsoft Windows kernel-mode HTTP driver for maximum performance",
            IsKernelMode = true,
            MaxConnections = 500000,
            SupportsHttp2 = true,
            PlatformRequirement = "Windows Only",
            PerformanceNote = "⚡ PRODUCTION: Highest throughput, lowest CPU overhead. Use for serious production workloads."
        };

        public static ServerEngineInfo Iocp { get; } = new()
        {
            Name = "Iocp",
            DisplayName = "IOCP (I/O Completion Ports)",
            Description = "Managed I/O completion ports with HTTP/2 support",
            IsKernelMode = false,
            MaxConnections = 100000,
            SupportsHttp2 = true,
            PlatformRequirement = "Cross-Platform",
            PerformanceNote = "📊 HIGH: Good balance of performance and portability."
        };

        public static ServerEngineInfo HttpListener { get; } = new()
        {
            Name = "HttpListener",
            DisplayName = "HttpListener (Managed)",
            Description = "Basic managed HTTP server, fallback option",
            IsKernelMode = false,
            MaxConnections = 10000,
            SupportsHttp2 = false,
            PlatformRequirement = "Cross-Platform",
            PerformanceNote = "🐌 BASIC: Lower overhead, good for development/testing."
        };

        public static ServerEngineInfo GetEngineInfo(string engineName)
        {
            return engineName switch
            {
                "HttpSys" => HttpSys,
                "Iocp" => Iocp,
                "HttpListener" => HttpListener,
                _ => HttpListener
            };
        }

        public static ServerEngineInfo GetRecommendedEngine(bool kernelModeAvailable)
        {
            if (kernelModeAvailable)
                return HttpSys;
            return Iocp;
        }
    }
}
