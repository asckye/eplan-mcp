using EplanMcp.Host.Audit;
using EplanMcp.Host.Bridge;
using EplanMcp.Host.Exports;
using EplanMcp.Host.Http;
using EplanMcp.Host.Importing;
using EplanMcp.Host.Packs;
using EplanMcp.Host.Plans;
using EplanMcp.Host.Safety;
using EplanMcp.Host.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EplanMcp.Host;

/// <summary>Service registration shared by <c>serve</c> and the tests: Bridge access, MCP server, tools.</summary>
internal static class McpServerSetup
{
    /// <summary>Registers everything except the transport, which the caller chooses.</summary>
    public static IMcpServerBuilder AddEplanMcp(this IServiceCollection services)
    {
        services.AddSingleton<IBridgeDiscovery>(_ => new PipeBridgeDiscovery());
        services.AddSingleton<IBridgeConnector, PipeBridgeConnector>();
        AddWatchedBridge(services);

        // serve registers the locations it loaded the configuration from; tests get the environment's.
        services.TryAddSingleton(_ => HostDataLocations.FromEnvironment());
        services.TryAddSingleton(provider => SuspensionStore.For(provider.GetRequiredService<HostDataLocations>()));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<PropertySchemaPaging>();
        services.TryAddSingleton<ApiTryPages>();
        services.TryAddSingleton(_ => ApiIndex.Load());
        services.TryAddSingleton<ActionCatalogReader>();
        services.TryAddSingleton<PropertyGetPaging>();
        services.TryAddSingleton<TaskRegistry>();
        services.TryAddSingleton<PlanTrust>();

        // serve registers the configuration it loaded; tests get the defaults, never a developer's own file.
        services.TryAddSingleton(provider => HostConfig.Defaults(provider.GetRequiredService<HostDataLocations>()));
        services.TryAddSingleton(provider => new AuditLog(provider.GetRequiredService<HostDataLocations>().Audit, provider.GetRequiredService<TimeProvider>(), provider.GetService<HttpCaller>()));
        services.TryAddSingleton<DanglingWrites>();
        services.TryAddSingleton(provider => new PlanStore(provider.GetRequiredService<HostDataLocations>(), provider.GetRequiredService<AuditLog>())
        {
            Clock = provider.GetRequiredService<TimeProvider>(),
            LifetimeHours = provider.GetRequiredService<HostConfig>().PlanLifetimeHours,
        });
        services.AddHostedService<PlanStoreCleanup>();
        services.TryAddSingleton<PlanSettlement>();
        services.AddHostedService(provider => provider.GetRequiredService<PlanSettlement>());

        // Approval channels are registered in the order they are tried (ADR-0011), which no setting changes: the Workbench
        // while it runs, then EPLAN's dialog (ADR-0014 decision 4). With none, approvals are refused.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IApprovalChannel, WorkbenchChannel>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IApprovalChannel, EplanDialogChannel>());
        services.TryAddSingleton<ApprovalService>();
        services.TryAddSingleton<BackupFolders>();
        services.TryAddSingleton<PlanProjectBackup>();
        services.TryAddSingleton<PlanOrchestrator>();
        services.AddWritePipeline();
        services.TryAddSingleton<ExportFolders>();
        services.TryAddSingleton<ExportRunner>();
        services.TryAddSingleton(ActionRunCatalog.Process);
        services.TryAddSingleton<ImportFiles>();
        AddPackServices(services);
        services.PostConfigure<McpServerOptions>(options => ToolSchemas.Harden(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PropertySchemaContract.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PropertyGetTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => ObjectReadSchema.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => SelectionTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PropertySetContract.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PlacementCreateContract.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => AnnotationCreateContract.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PlacementUpdateContract.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PlacementEditTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => GraphicEditTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => MacroStoreTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PlacementDeleteTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PotentialUpdateTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => ContextSchema.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => CabinetTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => RuleTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => WorkflowResults.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PlanTools.Configure(options.ToolCollection ?? []));
        services.PostConfigure<McpServerOptions>(options => PlanToolSchema.Configure(options.ToolCollection ?? []));
        services.AddOptions<McpServerOptions>().PostConfigure<HostConfig, ToolProfileChoice>((options, config, profile) => ActionRunSchema.Configure(options, profile.Profile != ToolProfile.Core ? config : config with { ActionRun = ActionRunSwitch.Off }));
        services.AddOptions<McpServerOptions>().PostConfigure<HostConfig, ToolProfileChoice>((options, config, profile) => ActionTrySchema.Configure(options, profile.Profile != ToolProfile.Core && config.ActionTry == ActionRunSwitch.On));
        services.TryAddSingleton(new ToolProfileChoice(ToolProfile.Full));
        services.AddOptions<McpServerOptions>().PostConfigure<HostConfig, ToolProfileChoice>((options, config, profile) => ApiTrySchema.Configure(options, config.ApiTry == ActionRunSwitch.On && profile.Profile != ToolProfile.Core));
        services.TryAddSingleton<ToolRegistry>();
        // HTTP mode registers HttpCaller first: that Host serves one EPLAN process and must not start another (ADR-0018).
        services.TryAddSingleton(Lifecycle);
        services.AddOptions<McpServerOptions>().PostConfigure<ToolProfileChoice, ToolRegistry>(ApplyProfile);

        services.AddOptions<McpServerOptions>().PostConfigure<ToolRegistry>((options, registry) => UsageTools.Configure(options, registry.Explained));
        services.AddOptions<McpServerOptions>().PostConfigure<ToolRegistry>(DiscoveryTools.Configure);

        // Tool order in tools/list stays fixed (group, then name) so clients can cache prompts (ADR-0006).
        return services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = "eplanmcp", Title = "EplanMcp", Version = HostInfo.Version };
                options.ServerInstructions = ServerInstructions.Text;
            })
            .WithTools<SessionTools>(HostJson.Options)
            .WithTools<ProjectTools>(HostJson.Options)
            .WithTools<RevisionTools>(HostJson.Options)
            .WithTools<ApiTools>(HostJson.Options)
            .WithTools<ActionCatalogTools>(HostJson.Options)
            .WithTools<ApiTryTools>(HostJson.Options)
            .WithTools<SymbolTools>(HostJson.Options)
            .WithTools<PageTools>(HostJson.Options)
            .WithTools<PageOpenTools>(HostJson.Options)
            .WithTools<SelectionTools>(HostJson.Options)
            .WithTools<PageReviewTools>(HostJson.Options)
            .WithTools<PageWriteTools>(HostJson.Options)
            .WithTools<PageTextReplaceTools>(HostJson.Options)
            .WithTools<PlacementCreateTools>(HostJson.Options)
            .WithTools<AnnotationCreateTools>(HostJson.Options)
            .WithTools<PlacementUpdateTools>(HostJson.Options)
            .WithTools<PlacementEditTools>(HostJson.Options)
            .WithTools<GraphicEditTools>(HostJson.Options)
            .WithTools<PlacementDeleteTools>(HostJson.Options)
            .WithTools<PotentialUpdateTools>(HostJson.Options)
            .WithTools<PropertySetTools>(HostJson.Options)
            .WithTools<PageDestructiveTools>(HostJson.Options)
            .WithTools<DeviceTools>(HostJson.Options)
            .WithTools<DeviceWriteTools>(HostJson.Options)
            .WithTools<DeviceDestructiveTools>(HostJson.Options)
            .WithTools<ConnectionTools>(HostJson.Options)
            .WithTools<CircuitTraceTools>(HostJson.Options)
            .WithTools<ConnectionWriteTools>(HostJson.Options)
            .WithTools<ConnectionCreateTools>(HostJson.Options)
            .WithTools<ConnectionDestructiveTools>(HostJson.Options)
            .WithTools<CableTools>(HostJson.Options)
            .WithTools<CableDestructiveTools>(HostJson.Options)
            .WithTools<CableGenerateTools>(HostJson.Options)
            .WithTools<TerminalTools>(HostJson.Options)
            .WithTools<LayoutTools>(HostJson.Options)
            .WithTools<LayoutWriteTools>(HostJson.Options)
            .WithTools<ModelViewTools>(HostJson.Options)
            .WithTools<LayoutRemoveTools>(HostJson.Options)
            .WithTools<TerminalDestructiveTools>(HostJson.Options)
            .WithTools<PlcTools>(HostJson.Options)
            .WithTools<PartTools>(HostJson.Options)
            .WithTools<PropertySchemaTools>(HostJson.Options)
            .WithTools<PropertyGetTools>(HostJson.Options)
            .WithTools<ObjectReadTools>(HostJson.Options)
            .WithTools<PartMasterDataTools>(HostJson.Options)
            .WithTools<PartBuildTools>(HostJson.Options)
            .WithTools<TranslationImportTools>(HostJson.Options)
            .WithTools<TranslationKeywordTools>(HostJson.Options)
            .WithTools<TranslationAddTools>(HostJson.Options)
            .WithTools<PlcRackTools>(HostJson.Options)
            .WithTools<CircuitTools>(HostJson.Options)
            .WithTools<DiscoveryTools>(HostJson.Options)
            .WithTools<SessionLifecycleTools>(HostJson.Options)
            .WithTools<ConnectionRouteTools>(HostJson.Options)
            .WithTools<MessageTools>(HostJson.Options)
            .WithTools<CheckTools>(HostJson.Options)
            .WithTools<CheckWriteTools>(HostJson.Options)
            .WithTools<ReportWriteTools>(HostJson.Options)
            .WithTools<ReportCreateTools>(HostJson.Options)
            .WithTools<ProjectWriteTools>(HostJson.Options)
            .WithTools<StructureTools>(HostJson.Options)
            .WithTools<StructureRenameTools>(HostJson.Options)
            .WithTools<ProjectSessionTools>(HostJson.Options)
            .WithTools<PlcReaddressTools>(HostJson.Options)
            .WithTools<CableReassignTools>(HostJson.Options)
            .WithTools<MasterDataUpdateTools>(HostJson.Options)
            .WithTools<ShieldTools>(HostJson.Options)
            .WithTools<PlcGenerateTools>(HostJson.Options)
            .WithTools<ReportSettingsTools>(HostJson.Options)
            .WithTools<LanguageWriteTools>(HostJson.Options)
            .WithTools<LanguageDestructiveTools>(HostJson.Options)
            .WithTools<ProjectDestructiveTools>(HostJson.Options)
            .WithTools<MacroTools>(HostJson.Options)
            .WithTools<MacroWriteTools>(HostJson.Options)
            .WithTools<MacroStoreTools>(HostJson.Options)
            .WithTools<PlaceholderTools>(HostJson.Options)
            .WithTools<PlaceholderWriteTools>(HostJson.Options)
            .WithTools<ExportTools>(HostJson.Options)
            .WithTools<ImageExportTools>(HostJson.Options)
            .WithTools<ProjectExportTools>(HostJson.Options)
            .WithTools<PlcExportTools>(HostJson.Options)
            .WithTools<ImportTools>(HostJson.Options)
            .WithTools<PdfCommentsImportTools>(HostJson.Options)
            .WithTools<ProjectCreateTools>(HostJson.Options)
            .WithTools<ListImportTools>(HostJson.Options)
            .WithTools<PlcImportTools>(HostJson.Options)
            .WithTools<MasterDataExportTools>(HostJson.Options)
            .WithTools<ActionRunTools>(HostJson.Options)
            .WithTools<ActionTryTools>(HostJson.Options)
            .WithTools<PackTools>(HostJson.Options)
            .WithTools<PackStyleTools>(HostJson.Options)
            .WithTools<PluginLibraryTools>(HostJson.Options)
            .WithTools<PluginEnableTools>(HostJson.Options)
            .WithTools<PluginInstallTools>(HostJson.Options)
            .WithTools<AssetTools>(HostJson.Options)
            .WithTools<CabinetTools>(HostJson.Options)
            .WithTools<ContextTools>(HostJson.Options)
            .WithTools<WorkflowTools>(HostJson.Options)
            .WithTools<RuleTools>(HostJson.Options)
            .WithTools<PlanTools>(HostJson.Options)
            .WithTools<PlanApplyTools>(HostJson.Options)
            .WithTools<UsageTools>(HostJson.Options)
            .WithTools<DrawingGuideTools>(HostJson.Options)
            .WithResources<DrawingGuideResources>()
            .WithResources<PackResources>()
            .WithResources<PlanTools>()
            .WithResources<PlanApplyTools>()
            .WithPrompts<EngineeringPrompts>(HostJson.Options)
            .WithMessageFilters(filters => filters.AddIncomingFilter(PlanApplyTools.CancelApply))
            .WithRequestFilters(filters => filters.AddCallToolFilter(UnknownArgumentFilter.Apply));
    }

    /// <summary>Applies the profile's tools and the matching server instructions, resources and prompts.</summary>
    private static void ApplyProfile(McpServerOptions options, ToolProfileChoice choice, ToolRegistry registry)
    {
        registry.Apply(options.ToolCollection ?? [], choice.Profile);
        options.ServerInstructions = ServerInstructions.Text + (options.ToolCollection?.Any(t => t.ProtocolTool.Name == ContextTools.GetTool) == true ? ServerInstructions.Plugins : string.Empty);

        // The pack resources belong to the pack toolset, which only the full profile offers directly (ADR-0022). ADR-0070:
        // the drawing profile keeps the drawing references, and a profile offers each prompt whose tools it all offers.
        if (choice.Profile != ToolProfile.Full)
        {
            HashSet<string> offered = [.. (options.ToolCollection ?? []).Select(t => t.ProtocolTool.Name)];
            foreach (McpServerResource resource in options.ResourceCollection?.Where(r => choice.Profile != ToolProfile.Drawing
                || !r.ProtocolResourceTemplate.UriTemplate.StartsWith(DrawingGuideResources.Root, StringComparison.Ordinal)).ToList() ?? [])
            { options.ResourceCollection!.Remove(resource); }
            foreach (McpServerPrompt prompt in options.PromptCollection?.Where(p => !EngineeringPrompts.Offered(p.ProtocolPrompt.Name, offered)).ToList() ?? [])
            { options.PromptCollection!.Remove(prompt); }
        }
    }

    /// <summary>The packs, plugins and drawing style services (M6, ADR-0047, ADR-0070).</summary>
    private static void AddPackServices(IServiceCollection services)
    {
        services.TryAddSingleton<PackLibrary>();
        services.TryAddSingleton<PluginStateStore>();
        services.TryAddSingleton<PluginEnableService>();
        services.TryAddSingleton<PluginLibrarySource>();
        services.TryAddSingleton<KnowledgeReviewService>();
        services.TryAddSingleton<DrawingStyleReader>();
        services.TryAddSingleton<BindingService>();
        services.TryAddSingleton<PackInstaller>();
        services.TryAddSingleton<IReferenceProjectSteps, GapOnlyReferenceProjectSteps>();
    }

    /// <summary>ADR-0063: every Bridge call passes the EPLAN window watch, which looks once when EPLAN is busy behind a window.</summary>
    private static void AddWatchedBridge(IServiceCollection services)
    {
        services.AddSingleton<BridgeClient>();
        services.AddSingleton<IBridgeClient>(provider => new WatchingBridgeClient(provider.GetRequiredService<BridgeClient>(), provider.GetRequiredService<Addin.WindowWatch>()));
        services.TryAddSingleton<Addin.IEplanProcesses, Addin.EplanProcesses>();
        services.TryAddSingleton<Addin.WindowWatch>();
    }

    /// <summary>Starting and closing EPLAN (ADR-0058) with the window watch's setting and audit (ADR-0063).</summary>
    private static Addin.EplanLifecycle Lifecycle(IServiceProvider services) => Addin.EplanLifecycle.ForMachine(
        pinned: services.GetService<HttpPinned>() is not null, // ADR-0067: only an HTTP service given --process is pinned
        closeHarmless: services.GetRequiredService<HostConfig>().EplanWindowWatch == EplanWindowWatch.Close,
        watch: services.GetRequiredService<Addin.WindowWatch>());
}
