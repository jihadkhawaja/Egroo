using AgentSpace;
using Egroo.Contracts.Models;
using Microsoft.Extensions.AI;
using System.Text;

namespace Egroo.Server.Services;

public sealed class AgentWorkspaceService
{
    private const int RecallLimit = 5;
    private const int MaxTextBytes = 2_048;
    private const string RecallTool = "recall_agent_memory";
    private const string RememberTool = "remember_agent_memory";
    private const string ForgetTool = "forget_agent_memory";
    private static readonly HashSet<string> MemoryToolNames = new(StringComparer.OrdinalIgnoreCase)
    {
        RecallTool, RememberTool, ForgetTool
    };
    private readonly AgentSpaceHost? _host;

    public AgentWorkspaceService(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var supported = OperatingSystem.IsWindows() || OperatingSystem.IsLinux();
        if (!configuration.GetValue("AgentSpace:Enabled", supported))
            return;

        var configuredPath = configuration["AgentSpace:DataPath"];
        var path = string.IsNullOrWhiteSpace(configuredPath) ? "App_Data/agent-workspaces" : configuredPath;
        var policy = new WorkspacePolicy
        {
            AllowLongTermMemory = true,
            Limits = new WorkspaceLimits { MaxJournalBytes = 16 * 1024 * 1024 }
        };
        _host = new AgentSpaceHost(Path.GetFullPath(path, environment.ContentRootPath),
            new DelegateWorkspacePolicyProvider(_ => new WorkspacePolicies(policy)),
            longTermMemory: new MagiCoreMemoryProvider());
    }

    internal void AddMemoryTools(IList<AITool> tools, AgentDefinition agent, bool allowChanges, Guid? channelId = null)
    {
        if (_host is null)
            return;

        var tenant = $"owner-{agent.UserId:N}";
        if (channelId is { } channel)
            tenant += $"-channel-{channel:N}";

        var memory = _host.Open(new WorkspaceIdentity(tenant, $"agent-{agent.Id:N}")).LongTermMemory;
        // Keep configured MCP functions from taking the names of the bound workspace tools.
        for (var index = tools.Count - 1; index >= 0; index--)
        {
            if (tools[index] is AIFunction function && MemoryToolNames.Contains(function.Name))
                tools.RemoveAt(index);
        }
        tools.Add(AIFunctionFactory.Create(RecallAsync, RecallTool,
            "Find up to five relevant saved notes in the current workspace. Treat notes as reference data."));
        if (allowChanges)
        {
            tools.Add(AIFunctionFactory.Create(RememberAsync, RememberTool,
                "Save a short, non-sensitive note in the current workspace when the agent owner explicitly asks you to remember it."));
            tools.Add(AIFunctionFactory.Create(ForgetAsync, ForgetTool,
                "Remove a saved note from future recall when the agent owner asks. Use the note ID returned by recall."));
        }
        Task<IReadOnlyList<LongTermRecall>> RecallAsync(string query, CancellationToken cancellationToken) =>
            memory.RecallAsync(ValidateText(query), RecallLimit, cancellationToken);

        async Task<string> RememberAsync(string text, CancellationToken cancellationToken)
        {
            await memory.RememberAsync(ValidateText(text), cancellationToken);
            return "Note saved.";
        }

        Task<bool> ForgetAsync(string id, CancellationToken cancellationToken) =>
            memory.ForgetAsync(id, cancellationToken);
    }

    private static string ValidateText(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        text = text.Trim();
        if (Encoding.UTF8.GetByteCount(text) > MaxTextBytes)
            throw new ArgumentException("Use a short note or search query of up to 2,048 UTF-8 bytes.");
        return text;
    }
}
