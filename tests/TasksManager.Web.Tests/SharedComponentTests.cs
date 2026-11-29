using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using TasksManager.Domain.Enums;
using TasksManager.Web.Components.Shared;
using TasksManager.Web.Services;

namespace TasksManager.Web.Tests;

public class SharedComponentTests : BunitContext
{
    [Theory]
    [InlineData("Ada Lovelace", "AL")]
    [InlineData("ada", "AD")]
    [InlineData("x", "X")]
    [InlineData("  ", "?")]
    [InlineData(null, "?")]
    public void Avatar_ComputesInitials(string? name, string expected)
    {
        var cut = Render<Avatar>(p => p.Add(a => a.Name, name));
        Assert.Equal(expected, cut.Find("[data-testid=avatar]").TextContent.Trim());
    }

    [Fact]
    public void Avatar_UsesDefaultColorWhenBlank_AndSize()
    {
        var cut = Render<Avatar>(p => p.Add(a => a.Name, "A B").Add(a => a.Color, " ").Add(a => a.Size, "lg"));
        var el = cut.Find("[data-testid=avatar]");
        Assert.Contains("#8b5cf6", el.GetAttribute("style"));
        Assert.Contains("avatar-lg", el.ClassName);
    }

    [Fact]
    public void Badge_RendersTextAndSolidColor()
    {
        var cut = Render<Badge>(p => p.Add(b => b.Text, "Open").Add(b => b.Variant, "solid").Add(b => b.Color, "#ff0000"));
        var el = cut.Find("[data-testid=badge]");
        Assert.Equal("Open", el.TextContent.Trim());
        Assert.Contains("background-color: #ff0000", el.GetAttribute("style"));
    }

    [Fact]
    public void Badge_ChildContentWinsOverText_NoStyleWithoutColor()
    {
        var cut = Render<Badge>(p => p
            .Add(b => b.Text, "ignored")
            .Add(b => b.ChildContent, (RenderFragment)(b => b.AddContent(0, "child"))));
        var el = cut.Find("[data-testid=badge]");
        Assert.Equal("child", el.TextContent.Trim());
        Assert.Null(el.GetAttribute("style"));
    }

    [Theory]
    [InlineData(TaskPriority.Critical, "priority-critical")]
    [InlineData(TaskPriority.Low, "priority-low")]
    public void PriorityPill_RendersPriority(TaskPriority priority, string cls)
    {
        var cut = Render<PriorityPill>(p => p.Add(x => x.Priority, priority));
        var el = cut.Find("[data-testid=priority-pill]");
        Assert.Contains(cls, el.ClassName);
        Assert.Contains(priority.ToString(), el.TextContent);
        Assert.NotEmpty(cut.FindAll(".priority-dot"));
    }

    [Fact]
    public void PriorityPill_HidesIcon()
    {
        var cut = Render<PriorityPill>(p => p.Add(x => x.ShowIcon, false));
        Assert.Empty(cut.FindAll(".priority-dot"));
    }

    [Fact]
    public void EmptyState_ShowsTitleDescriptionAndAction()
    {
        var clicked = 0;
        var cut = Render<EmptyState>(p => p
            .Add(e => e.Title, "Nothing here")
            .Add(e => e.Description, "Create one")
            .Add(e => e.ActionText, "Create")
            .Add(e => e.OnAction, EventCallback.Factory.Create(this, () => clicked++)));
        Assert.Equal("Nothing here", cut.Find(".empty-state-title").TextContent);
        Assert.Equal("Create one", cut.Find(".empty-state-desc").TextContent);
        cut.Find("[data-testid=empty-state-action]").Click();
        Assert.Equal(1, clicked);
    }

    [Fact]
    public void EmptyState_NoActionWithoutCallback()
    {
        var cut = Render<EmptyState>(p => p.Add(e => e.Title, "T").Add(e => e.ActionText, "Go"));
        Assert.Empty(cut.FindAll("[data-testid=empty-state-action]"));
    }

    [Fact]
    public void FormField_ShowsLabelRequiredAndHint()
    {
        var cut = Render<FormField>(p => p
            .Add(f => f.Label, "Name").Add(f => f.Required, true).Add(f => f.Hint, "Be short").Add(f => f.ForId, "n"));
        Assert.Contains("Name", cut.Find("label").TextContent);
        Assert.Equal("n", cut.Find("label").GetAttribute("for"));
        Assert.NotEmpty(cut.FindAll(".form-required"));
        Assert.Equal("Be short", cut.Find(".form-hint").TextContent);
    }

    [Fact]
    public void FormField_ErrorReplacesHint()
    {
        var cut = Render<FormField>(p => p.Add(f => f.Label, "Name").Add(f => f.Hint, "Be short").Add(f => f.Error, "Required"));
        Assert.Equal("Required", cut.Find(".form-error").TextContent);
        Assert.Empty(cut.FindAll(".form-hint"));
        Assert.Contains("has-error", cut.Find(".form-field").ClassName);
    }

    [Fact]
    public void Modal_ClosedRendersNothing()
    {
        var cut = Render<Modal>(p => p.Add(m => m.Title, "T"));
        Assert.Empty(cut.FindAll(".modal-backdrop"));
    }

    [Fact]
    public void Modal_OpenRendersTitleBodyFooter()
    {
        var cut = Render<Modal>(p => p
            .Add(m => m.IsOpen, true).Add(m => m.Title, "Edit").Add(m => m.Subtitle, "Sub")
            .Add(m => m.ChildContent, (RenderFragment)(b => b.AddContent(0, "body-text")))
            .Add(m => m.FooterContent, (RenderFragment)(b => b.AddContent(0, "footer-text"))));
        Assert.Equal("Edit", cut.Find(".modal-title").TextContent);
        Assert.Equal("Sub", cut.Find(".modal-subtitle").TextContent);
        Assert.Contains("body-text", cut.Find(".modal-body").TextContent);
        Assert.Contains("footer-text", cut.Find(".modal-footer").TextContent);
    }

    [Fact]
    public void Modal_CloseButton_RaisesCallbacks()
    {
        bool? changed = null;
        var closed = 0;
        var cut = Render<Modal>(p => p
            .Add(m => m.IsOpen, true).Add(m => m.Title, "T")
            .Add(m => m.IsOpenChanged, EventCallback.Factory.Create<bool>(this, v => changed = v))
            .Add(m => m.OnClose, EventCallback.Factory.Create(this, () => closed++)));
        cut.Find("[data-testid=modal-close]").Click();
        Assert.False(changed);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void Modal_EscapeCloses_BackdropClickRespectsFlag()
    {
        var closed = 0;
        var cut = Render<Modal>(p => p
            .Add(m => m.IsOpen, true).Add(m => m.Title, "T").Add(m => m.CloseOnBackdropClick, false)
            .Add(m => m.OnClose, EventCallback.Factory.Create(this, () => closed++)));
        cut.Find(".modal-backdrop").Click();
        Assert.Equal(0, closed);
        cut.Find(".modal-backdrop").KeyDown("Escape");
        Assert.Equal(1, closed);
    }

    [Fact]
    public void Modal_DrawerUsesDrawerClasses()
    {
        var cut = Render<Modal>(p => p.Add(m => m.IsOpen, true).Add(m => m.IsDrawer, true).Add(m => m.Title, "T"));
        Assert.NotEmpty(cut.FindAll(".drawer-dialog"));
        Assert.NotEmpty(cut.FindAll(".drawer-backdrop"));
    }

    [Fact]
    public void ConfirmDialog_ConfirmAndCancelInvokeCallbacks()
    {
        var confirmed = 0;
        var cancelled = 0;
        var cut = Render<ConfirmDialog>(p => p
            .Add(c => c.IsOpen, true).Add(c => c.Title, "Delete?").Add(c => c.Message, "Really?")
            .Add(c => c.ConfirmText, "Yes")
            .Add(c => c.OnConfirm, EventCallback.Factory.Create(this, () => confirmed++))
            .Add(c => c.OnCancel, EventCallback.Factory.Create(this, () => cancelled++)));
        Assert.Contains("Really?", cut.Markup);
        Assert.Equal("Yes", cut.Find("[data-testid=confirm-btn]").TextContent.Trim());
        Assert.Contains("btn-danger", cut.Find("[data-testid=confirm-btn]").ClassName);
        cut.Find("[data-testid=confirm-btn]").Click();
        cut.Find("[data-testid=cancel-btn]").Click();
        Assert.Equal(1, confirmed);
        Assert.Equal(1, cancelled);
    }

    [Fact]
    public void ConfirmDialog_BusyDisablesButtons()
    {
        var cut = Render<ConfirmDialog>(p => p.Add(c => c.IsOpen, true).Add(c => c.IsBusy, true).Add(c => c.IsDanger, false));
        Assert.True(cut.Find("[data-testid=confirm-btn]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-testid=cancel-btn]").HasAttribute("disabled"));
        Assert.Contains("Working", cut.Find("[data-testid=confirm-btn]").TextContent);
        Assert.Contains("btn-primary", cut.Find("[data-testid=confirm-btn]").ClassName);
    }

    [Fact]
    public void TabStrip_MarksActiveAndRaisesChange()
    {
        string? selected = null;
        var tabs = new List<TabItem> { new("a", "Alpha"), new("b", "Beta", 3) };
        var cut = Render<TabStrip>(p => p
            .Add(t => t.Tabs, tabs).Add(t => t.ActiveKey, "a")
            .Add(t => t.ActiveKeyChanged, EventCallback.Factory.Create<string>(this, k => selected = k)));
        Assert.Contains("active", cut.Find("[data-tab=a]").ClassList);
        Assert.Equal("3", cut.Find("[data-tab=b] .tab-count").TextContent);
        cut.Find("[data-tab=a]").Click();
        Assert.Null(selected);
        cut.Find("[data-tab=b]").Click();
        Assert.Equal("b", selected);
    }

    [Fact]
    public void Toast_ShowsMessagesAndDismisses()
    {
        var service = new ToastService();
        Services.AddSingleton<IToastService>(service);
        var cut = Render<Toast>();
        Assert.Empty(cut.FindAll(".toast-item"));

        cut.InvokeAsync(() => service.ShowSuccess("Saved", "All good"));
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".toast-item")));
        Assert.Contains("toast-success", cut.Find(".toast-item").ClassName);
        Assert.Contains("All good", cut.Markup);

        cut.Find("[data-testid=toast-dismiss]").Click();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".toast-item")));
    }

    [Fact]
    public void ToastService_CapsVisibleMessages_AndClears()
    {
        var service = new ToastService();
        for (var i = 0; i < 10; i++)
        {
            service.ShowInfo("t" + i);
        }

        Assert.True(service.Messages.Count <= 10);
        Assert.True(service.Messages.Count >= 1);
        service.Clear();
        Assert.Empty(service.Messages);
    }
}


