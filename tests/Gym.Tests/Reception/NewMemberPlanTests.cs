using System.Windows;
using System.Windows.Controls;
using Gym.Contracts;
using Gym.Reception.Pages;
using Gym.Tests.Cafeteria;
using Gym.UI;

namespace Gym.Tests.Reception;

public sealed class NewMemberPlanTests
{
    private static readonly PlanDto[] Plans = [new(1, 30, 20m, true), new(2, 90, 50m, true), new(3, 180, 90m, true)];

    [Fact]
    public void One_plan_is_chosen_at_a_time_and_going_back_to_an_earlier_one_counts() => Sta.Run(() =>
    {
        var chosen = new List<int>();
        var cards = NewMemberPage.PlanCards(Plans, 1, AppLanguage.English, enabled: true, plan => chosen.Add(plan.Id));

        Show(cards);
        Assert.Equal([1], Checked());

        foreach (var (press, id) in new[] { (1, 2), (2, 3), (0, 1), (1, 2) })
        {
            cards[press].IsChecked = true;
            Assert.Equal([id], Checked());
            Assert.Equal(id, chosen[^1]);
        }

        Assert.Equal([2, 3, 1, 2], chosen);

        int[] Checked() => [.. cards.Where(card => card.IsChecked == true).Select(card => ((PlanDto)card.Tag).Id)];
    });

    /// <summary>What was wrong until 0.9.0, so that the test above is known to see it.</summary>
    [Fact]
    public void Without_the_group_name_every_pressed_card_stays_chosen() => Sta.Run(() =>
    {
        var cards = NewMemberPage.PlanCards(Plans, 1, AppLanguage.English, enabled: true, _ => { });
        foreach (var card in cards)
        {
            card.GroupName = "";
        }

        Show(cards);
        cards[1].IsChecked = true;

        Assert.True(cards[0].IsChecked);
        Assert.True(cards[1].IsChecked);
    });

    /// <summary>As on the page: the cards are the source of an ItemsControl, laid out (no theme in the tests, so with its own template).</summary>
    private static void Show(IReadOnlyList<RadioButton> cards)
    {
        var list = new ItemsControl
        {
            Template = new ControlTemplate(typeof(ItemsControl)) { VisualTree = new FrameworkElementFactory(typeof(ItemsPresenter)) },
            ItemsSource = cards,
        };
        list.Measure(new Size(800, 600));
        list.Arrange(new Rect(0, 0, 800, 600));
        list.UpdateLayout();
        Assert.All(cards, card => Assert.True(card.IsDescendantOf(list)));
    }
}
