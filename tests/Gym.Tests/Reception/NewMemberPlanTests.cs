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

        // As on the page: the cards are the source of an ItemsControl, laid out.
        var list = new ItemsControl { ItemsSource = cards };
        list.Measure(new Size(800, 600));
        list.Arrange(new Rect(0, 0, 800, 600));
        Assert.All(cards, card => Assert.True(list.IsAncestorOf(card)));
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
}
