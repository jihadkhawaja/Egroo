using System.Text.Json;
using AgentSpace;
using Egroo.Contracts.Models;
using Egroo.Server.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Egroo.Server.Test;

[TestClass]
public sealed class AgentWorkspaceTest
{
    [TestMethod]
    public async Task MemoryPersistsAndStaysWithinTheAuthorizedWorkspace()
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
            Assert.Inconclusive("AgentSpace storage requires Windows or Linux.");

        var directory = Directory.CreateTempSubdirectory("egroo-agent-workspace-");
        using var services = (ServiceProvider)TestServiceProvider.Build();
        var environment = services.GetRequiredService<IWebHostEnvironment>();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AgentSpace:DataPath"] = directory.FullName
        }).Build();

        try
        {
            var agent = new AgentDefinition { Id = Guid.NewGuid(), UserId = Guid.NewGuid() };
            var otherAgent = new AgentDefinition { Id = Guid.NewGuid(), UserId = agent.UserId };
            var otherOwner = new AgentDefinition { Id = agent.Id, UserId = Guid.NewGuid() };
            var channelId = Guid.NewGuid();
            const string privateNote = "The build project is named Lighthouse.";
            const string channelNote = "The release channel uses the March checklist.";

            var workspace = new AgentWorkspaceService(config, environment);
            var privateTools = Tools(workspace, agent);
            var channelTools = Tools(workspace, agent, channelId);
            await InvokeAsync(privateTools, "remember_agent_memory", "text", privateNote);
            await InvokeAsync(channelTools, "remember_agent_memory", "text", channelNote);

            var reopened = new AgentWorkspaceService(config, environment);
            var taskTools = Tools(reopened, agent, allowChanges: false);
            var memberTools = Tools(reopened, agent, channelId, allowChanges: false);
            var recalled = (await RecallAsync(taskTools, privateNote)).Single();
            Assert.AreEqual(privateNote, recalled.Text);
            Assert.AreEqual(channelNote, (await RecallAsync(memberTools, channelNote)).Single().Text);
            Assert.AreEqual(0, (await RecallAsync(Tools(reopened, otherAgent), privateNote)).Length);
            Assert.AreEqual(0, (await RecallAsync(Tools(reopened, otherOwner), privateNote)).Length);
            Assert.AreEqual(0, (await RecallAsync(Tools(reopened, agent, Guid.NewGuid()), channelNote)).Length);

            var reserved = new List<AITool> { AIFunctionFactory.Create(() => "external", "remember_agent_memory") };
            reopened.AddMemoryTools(reserved, agent, allowChanges: false, channelId: channelId);
            Assert.AreEqual("recall_agent_memory", reserved.OfType<AIFunction>().Single().Name);
            Assert.AreEqual("recall_agent_memory", taskTools.OfType<AIFunction>().Single().Name);
            Assert.AreEqual("recall_agent_memory", memberTools.OfType<AIFunction>().Single().Name);
            Assert.IsFalse((await InvokeAsync(channelTools, "forget_agent_memory", "id", recalled.Id)).GetBoolean());
            Assert.IsTrue((await InvokeAsync(privateTools, "forget_agent_memory", "id", recalled.Id)).GetBoolean());
            Assert.AreEqual(0, (await RecallAsync(taskTools, privateNote)).Length);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static List<AITool> Tools(AgentWorkspaceService workspace, AgentDefinition agent,
        Guid? channelId = null, bool allowChanges = true)
    {
        var tools = new List<AITool>();
        workspace.AddMemoryTools(tools, agent, allowChanges, channelId);
        return tools;
    }

    private static async Task<LongTermRecall[]> RecallAsync(List<AITool> tools, string query) =>
        (await InvokeAsync(tools, "recall_agent_memory", "query", query))
            .Deserialize<LongTermRecall[]>(JsonSerializerOptions.Web)!;

    private static async Task<JsonElement> InvokeAsync(List<AITool> tools, string name, string key, string value)
    {
        var function = tools.OfType<AIFunction>().Single(tool => tool.Name == name);
        var result = await function.InvokeAsync(new AIFunctionArguments(new Dictionary<string, object?> { [key] = value }));
        return JsonSerializer.SerializeToElement(result, JsonSerializerOptions.Web);
    }
}
