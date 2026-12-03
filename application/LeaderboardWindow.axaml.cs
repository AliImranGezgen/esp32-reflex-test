using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using PilotReflexChallenge.Models;

namespace PilotReflexChallenge;

public partial class LeaderboardWindow : Window
{
    public LeaderboardWindow()
    {
        InitializeComponent();

        KeyDown += OnKeyDown;
    }

    public void UpdateScores(
        IReadOnlyList<Participant> participants)
    {
        ShowPodium(
            participants.ElementAtOrDefault(0),
            FirstName,
            FirstScore);

        ShowPodium(
            participants.ElementAtOrDefault(1),
            SecondName,
            SecondScore);

        ShowPodium(
            participants.ElementAtOrDefault(2),
            ThirdName,
            ThirdScore);

        RankingList.ItemsSource = Enumerable.Range(3, 7)
            .Select(i =>
            {
                var participant =
                    participants.ElementAtOrDefault(i);

                return participant == null
                    ? $"{i + 1:00}.   ---"
                    : $"{i + 1:00}.   " +
                      $"{DisplayName(participant)} — " +
                      $"{participant.ReactionMs:F3} ms";
            })
            .ToList();
    }

    private static void ShowPodium(
        Participant? participant,
        TextBlock name,
        TextBlock score)
    {
        name.Text = participant == null
            ? "---"
            : DisplayName(participant);

        score.Text = participant == null
            ? "--- ms"
            : $"{participant.ReactionMs:F3} ms";
    }

    private static string DisplayName(
        Participant participant)
    {
        return string.IsNullOrWhiteSpace(
            participant.LastName)
                ? participant.FirstName
                : $"{participant.FirstName} " +
                  $"{participant.LastName[0]}.";
    }

    private void OnKeyDown(
        object? sender,
        KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            WindowState =
                WindowState == WindowState.FullScreen
                    ? WindowState.Normal
                    : WindowState.FullScreen;

            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            WindowState = WindowState.Normal;

            e.Handled = true;
        }
    }
}