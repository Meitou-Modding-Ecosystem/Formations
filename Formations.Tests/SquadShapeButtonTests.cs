using Meitou.Simulation;

namespace Formations.Tests;

/// <summary>
/// The Squads tab drop-down (docs/formations.md "Shapes"): the button opens the list of shapes, a row sets the shape and closes the list.
/// </summary>
public sealed class SquadShapeButtonTests
{
    /// <summary>
    /// A drop-down with the commands it sends.
    /// </summary>
    static (SquadShapeButton Button, SquadShapes Shapes, List<SimCommand> Sent) Make()
    {
        var shapes = new SquadShapes();
        var sent = new List<SimCommand>();
        return (new SquadShapeButton(shapes, () => 7, sent.Add), shapes, sent);
    }

    [Fact]
    public void A_click_on_the_button_opens_the_list_and_another_closes_it()
    {
        var (button, _, sent) = Make();

        button.Toggle("3");
        Assert.True(button.IsOpen(3));

        button.Toggle("3");
        Assert.False(button.IsOpen(3));
        Assert.Empty(sent);
    }

    [Fact]
    public void Opening_one_squads_list_closes_the_others()
    {
        var (button, _, _) = Make();

        button.Toggle("3");
        button.Toggle("5");

        Assert.False(button.IsOpen(3));
        Assert.True(button.IsOpen(5));
    }

    [Fact]
    public void Picking_a_row_sets_that_squads_shape_and_closes_the_list()
    {
        var (button, shapes, sent) = Make();
        button.Toggle("3");

        button.Pick("3:Wedge");

        Assert.False(button.IsOpen(3));
        var command = Assert.IsType<SetSquadShape>(Assert.Single(sent));
        Assert.Equal(new SetSquadShape(3, FormationShape.Wedge) { Tick = 7 }, command);
        Assert.Equal(FormationShape.Wedge, shapes.Of(3));
    }

    [Fact]
    public void Picking_the_shape_it_has_sends_nothing()
    {
        var (button, _, sent) = Make();
        button.Toggle("3");

        button.Pick("3:Line");

        Assert.False(button.IsOpen(3));
        Assert.Empty(sent);
    }

    [Theory]
    [InlineData("3")]
    [InlineData("x:Box")]
    [InlineData("3:Square")]
    [InlineData("3:99")]
    public void A_row_argument_that_is_not_a_squad_and_shape_is_ignored(string argument)
    {
        var (button, _, sent) = Make();

        button.Pick(argument);

        Assert.Empty(sent);
    }

    [Fact]
    public void The_rows_hang_under_the_button_inside_the_box()
    {
        var first = SquadShapeButton.RowPlacement(0);
        var last = SquadShapeButton.RowPlacement(FormationShapes.All.Count - 1);

        Assert.Equal(SquadShapeButton.Placement.Left, first.Left);
        Assert.Equal(SquadShapeButton.Placement.Width, first.Width);
        Assert.True(SquadShapeButton.ListTopPercent >= 4.9f + 19.5f);
        Assert.True(SquadShapeButton.ListTopPercent + FormationShapes.All.Count * SquadShapeButton.RowPercent <= 100);
        Assert.NotEqual(first.Top, last.Top);
    }
}
