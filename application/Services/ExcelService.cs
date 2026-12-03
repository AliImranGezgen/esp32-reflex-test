using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using ClosedXML.Excel;
using PilotReflexChallenge.Models;

namespace PilotReflexChallenge.Services;

public sealed class ExcelService
{
    public string FilePath { get; }

    public ExcelService()
    {
        string folder = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.MyDocuments),
            "PilotReflexChallenge");

        Directory.CreateDirectory(folder);

        FilePath = Path.Combine(folder,
            $"Reflex_{DateTime.Now:yyyy-MM-dd}.xlsx");
    }

    public void Save(Participant participant)
    {
        if (!participant.IsCompleted)
            throw new InvalidOperationException(
                "Üç geçerli deneme tamamlanmadı.");

        using var workbook = File.Exists(FilePath)
            ? new XLWorkbook(FilePath)
            : new XLWorkbook();

        var sheet = workbook.Worksheets
            .FirstOrDefault(x => x.Name == "Sonuclar")
            ?? workbook.Worksheets.Add("Sonuclar");

        string[] headers =
        {
            "Oturum ID", "Ad", "Soyad",
            "En Iyi Sure (us)", "En Iyi Sure (ms)",
            "En Iyi Skor Tarihi",
            "Deneme 1 (ms)", "Deneme 2 (ms)",
            "Deneme 3 (ms)"
        };

        for (int i = 0; i < headers.Length; i++)
            sheet.Cell(1, i + 1).Value = headers[i];

        sheet.Range("A1:I1").Style.Font.Bold = true;
        sheet.Range("A1:I1").Style.Fill.BackgroundColor =
            XLColor.DarkBlue;

        sheet.Range("A1:I1").Style.Font.FontColor =
            XLColor.White;

        sheet.SheetView.FreezeRows(1);

        // Tekrar kaydetme halinde ayni oturumu cogaltma.
        var existing = sheet.RowsUsed().Skip(1)
            .FirstOrDefault(r =>
                r.Cell(1).TryGetValue<uint>(out uint id)
                && id == participant.SessionId);

        int row = existing?.RowNumber()
            ?? (sheet.LastRowUsed()?.RowNumber() ?? 1) + 1;

        sheet.Cell(row, 1).Value = participant.SessionId;
        sheet.Cell(row, 2).Value = participant.FirstName;
        sheet.Cell(row, 3).Value = participant.LastName;
        sheet.Cell(row, 4).Value = participant.ReactionUs;
        sheet.Cell(row, 5).Value = participant.ReactionMs;
        sheet.Cell(row, 6).Value = participant.TestDate;

        for (int i = 0; i < 3; i++)
        {
            sheet.Cell(row, 7 + i).Value =
                participant.Attempts[i] / 1000m;
        }

        sheet.Cell(row, 5).Style.NumberFormat.Format =
            "0.000";

        sheet.Range(row, 7, row, 9)
            .Style.NumberFormat.Format = "0.000";

        sheet.Cell(row, 6).Style.DateFormat.Format =
            "dd.MM.yyyy HH:mm:ss";

        sheet.Columns().AdjustToContents();

        string tempPath = FilePath + ".tmp.xlsx";

        try
        {
            workbook.SaveAs(tempPath);
            File.Move(tempPath, FilePath, true);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    public List<Participant> Load()
    {
        var participants = new List<Participant>();

        if (!File.Exists(FilePath))
            return participants;

        using var workbook = new XLWorkbook(FilePath);

        var sheet = workbook.Worksheet("Sonuclar");

        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            var participant = new Participant
            {
                SessionId = row.Cell(1).GetValue<uint>(),
                FirstName = row.Cell(2).GetString(),
                LastName = row.Cell(3).GetString(),
                ReactionUs = row.Cell(4).GetValue<uint>(),
                TestDate = row.Cell(6).GetDateTime()
            };

            for (int i = 7; i <= 9; i++)
            {
                if (row.Cell(i).TryGetValue<decimal>(
                    out decimal ms) && !row.Cell(i).IsEmpty())
                {
                    participant.Attempts.Add(
                        (uint)(ms * 1000m));
                }
            }

            participants.Add(participant);
        }

        return participants;
    }
}