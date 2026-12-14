using System.Text.Json;
using SnowMcp.Core.Catalog;

namespace SnowMcp.Tests;

public class VariableCheckTests
{
    private const string Id = "a0000000000000000000000000000001";

    private static CatalogVariable V(string name, string type, bool mandatory = false, string? label = null, string? reference = null, VariableChoice[]? choices = null) =>
        new(name, label ?? name, type, null, mandatory, true, null, choices ?? [], reference, false, []);

    private static VariableCheckResult Run(object values, params CatalogVariable[] form) => VariableCheck.Run(form, Args.Of(values));

    private static readonly CatalogVariable Model = V("model", "select_box", true, "Model", choices: [new("14", "14 inch"), new("16", "16 inch")]);

    [Fact]
    public void Missing_mandatory_variable()
    {
        var r = Run(new { }, Model);
        Assert.False(r.Ok);
        Assert.Equal("Variables not valid: model (Model) is mandatory.", r.Message);
    }

    [Fact]
    public void Empty_string_counts_as_missing() => Assert.Equal("model (Model) is mandatory.", Assert.Single(Run(new { model = "" }, Model).Problems));

    [Fact]
    public void Unknown_variable_listed_last()
    {
        var r = Run(new { colour = "red" }, Model);
        Assert.Equal(["model (Model) is mandatory.", "colour is not a variable of this item."], r.Problems);
    }

    [Fact]
    public void Bad_choice() => Assert.Equal("model: \"15\" is not one of 14, 16.", Assert.Single(Run(new { model = "15" }, Model).Problems));

    [Fact]
    public void Numbers_and_booleans_become_strings()
    {
        var r = Run(new { model = 16, ok = true, extra = false, n = -3 }, Model, V("ok", "yes_no"), V("extra", "checkbox"), V("n", "numeric_scale"));
        Assert.True(r.Ok);
        Assert.Equal("16", r.Values["model"]);
        Assert.Equal("Yes", r.Values["ok"]);
        Assert.Equal("false", r.Values["extra"]);
        Assert.Equal("-3", r.Values["n"]);
    }

    [Theory]
    [InlineData("yes_no", "maybe", "x: \"maybe\" must be true or false.")]
    [InlineData("checkbox", "1", "x: \"1\" must be true or false.")]
    [InlineData("numeric_scale", "1.5", "x: \"1.5\" must be a whole number.")]
    [InlineData("date", "31.01.2027", "x: \"31.01.2027\" must be a date like 2027-01-31.")]
    [InlineData("date_time", "2027-01-31", "x: \"2027-01-31\" must be a date and time like 2027-01-31 14:00:00.")]
    [InlineData("reference", "Max Muster", "x: \"Max Muster\" must be a sys_id.")]
    [InlineData("requested_for", "../x", "x: \"../x\" must be a sys_id.")]
    [InlineData("list_collector", "a0000000000000000000000000000001,b", "x: \"a0000000000000000000000000000001,b\" must be sys_ids separated by commas.")]
    [InlineData("email", "a@b@c.de", "x: \"a@b@c.de\" must be one e-mail address.")]
    [InlineData("masked", "secret", "x: masked (password) fields cannot be set here.")]
    [InlineData("attachment", "file.txt", "x: attachments cannot be set here.")]
    public void Type_checks(string type, string value, string problem) =>
        Assert.Equal(problem, Assert.Single(Run(new Dictionary<string, string> { ["x"] = value }, V("x", type)).Problems));

    [Theory]
    [InlineData("date", "2027-01-31")]
    [InlineData("date_time", "2027-01-31 14:00:00")]
    [InlineData("reference", Id)]
    [InlineData("list_collector", Id + "," + Id)]
    [InlineData("email", "max.muster@example.local")]
    [InlineData("single_line_text", "^ORactive=false")]
    [InlineData("unknown_99", "anything")]
    public void Valid_values_pass(string type, string value) => Assert.True(Run(new Dictionary<string, string> { ["x"] = value }, V("x", type)).Ok);

    [Fact]
    public void Text_over_4000_characters() =>
        Assert.Equal("x is longer than 4000 characters.", Assert.Single(Run(new { x = new string('a', 4001) }, V("x", "multi_line_text")).Problems));

    [Fact]
    public void List_collector_as_array() => Assert.Equal(Id + "," + Id, Run(new { x = new[] { Id, Id } }, V("x", "list_collector")).Values["x"]);

    [Fact]
    public void Object_value_refused() =>
        Assert.Equal("x: value must be text, a number or true/false.", Assert.Single(Run(new { x = new { a = 1 } }, V("x", "single_line_text")).Problems));

    [Fact]
    public void Lookup_without_choices_is_text() => Assert.True(Run(new { x = "anything" }, V("x", "lookup_select_box")).Ok);

    [Fact]
    public void Mandatory_attachment_cannot_be_ordered_here()
    {
        var r = Run(new { }, V("file", "attachment", true));
        Assert.Equal("it needs an attachment", r.NotOrderableReason);
        Assert.Empty(r.Problems);
    }

    [Fact]
    public void Mandatory_unreadable_container_cannot_be_ordered_here()
    {
        var container = V("box", "container_start", true) with { Input = false, FieldsNotReadable = true };
        Assert.Equal("its form has fields Snow MCP cannot read", Run(new { }, container).NotOrderableReason);
    }

    [Fact]
    public void Container_fields_are_checked()
    {
        var container = V("box", "container_start") with { Input = false, Fields = [V("inner", "single_line_text", true)] };
        Assert.Equal("inner is mandatory.", Assert.Single(Run(new { }, container).Problems));
    }

    [Fact]
    public void Requested_for_value_is_reported()
    {
        Assert.Equal(Id, Run(new { requested_for = Id }, V("requested_for", "requested_for", true)).RequestedForId);
        Assert.Equal(Id, Run(new { requested_for = Id }, V("requested_for", "reference", reference: "sys_user")).RequestedForId);
        Assert.Null(Run(new { manager = Id }, V("manager", "reference", reference: "sys_user")).RequestedForId);
    }

    [Fact]
    public void Fixture_form()
    {
        using var doc = JsonDocument.Parse(Fixtures.Read("item-detail.json"));
        var form = VariableMapper.Map(doc.RootElement.GetProperty("result"));
        var r = VariableCheck.Run(form, Args.Of(new { requested_for = Id, model = "14", comments = "Projekt Phoenix" }));
        Assert.True(r.Ok, r.Message);
    }
}
