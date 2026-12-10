using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using WpfAnswerSheet.App.Services;
using WpfAnswerSheet.App.ViewModels;
using WpfAnswerSheet.Core;
using WpfAnswerSheet.PdfGen;
using Xunit;

namespace WpfAnswerSheet.Tests.ViewModels;

public sealed class BatchReviewViewModelTests
{
    private static AnswerSheetLayout CreateSampleLayout(int questionCount = 3, int choiceCount = 5)
    {
        return new AnswerSheetLayout(
            595f,
            842f,
            7,
            5,
            questionCount,
            choiceCount,
            [],
            []);
    }

    private static AnswerKey CreateSampleAnswerKey(double pointsPerQuestion = 1.0)
    {
        return new AnswerKey(
            SubjectCode: "CS101",
            CorrectAnswers: new Dictionary<int, string>
            {
                [1] = "A",
                [2] = "B",
                [3] = "C"
            },
            PointsPerQuestion: pointsPerQuestion);
    }

    private static GradedSheetResult CreateSampleGradedResult(
        string sourceFileName = "sheet_01.png",
        string? studentId = "6601001",
        string? subjectCode = "CS101",
        double score = 2.0,
        double maxScore = 3.0,
        int correctCount = 2,
        int wrongCount = 0,
        int blankCount = 1,
        int multiMarkCount = 0,
        IReadOnlyList<GradedQuestionResult>? questionResults = null,
        IReadOnlyList<string>? warnings = null)
    {
        return new GradedSheetResult(
            SourceFileName: sourceFileName,
            StudentId: studentId,
            SubjectCode: subjectCode,
            Score: score,
            MaxScore: maxScore,
            CorrectCount: correctCount,
            WrongCount: wrongCount,
            BlankCount: blankCount,
            MultiMarkCount: multiMarkCount,
            QuestionResults: questionResults ?? [],
            Warnings: warnings ?? []);
    }

    private static object CreateSampleOmrResult(IReadOnlyList<string>? warnings = null)
    {
        PropertyInfo? omrProp = typeof(SheetBatchItem).GetProperty(nameof(SheetBatchItem.OmrResult));
        Type? omrType = omrProp?.PropertyType;

        if (omrType is null)
            return new object();

        object instance;
        try
        {
            instance = Activator.CreateInstance(omrType)
                       ?? RuntimeHelpers.GetUninitializedObject(omrType);
        }
        catch
        {
            instance = RuntimeHelpers.GetUninitializedObject(omrType);
        }

        PropertyInfo? warningsProp = omrType.GetProperty("Warnings");
        if (warningsProp is not null && warningsProp.CanWrite)
        {
            warningsProp.SetValue(instance, (warnings ?? []).ToList());
        }

        PropertyInfo? questionsProp = omrType.GetProperty("Questions");
        if (questionsProp is not null && questionsProp.CanWrite && questionsProp.GetValue(instance) is null)
        {
            Type dictType = typeof(Dictionary<,>).MakeGenericType(
                typeof(int),
                questionsProp.PropertyType.IsGenericType
                    ? questionsProp.PropertyType.GetGenericArguments().Last()
                    : typeof(object));

            object? emptyDict = Activator.CreateInstance(dictType);
            if (emptyDict is not null)
            {
                questionsProp.SetValue(instance, emptyDict);
            }
        }

        return instance;
    }

    private static SheetBatchItem CreateSampleBatchItem(
        string fileName = "sheet_01.png",
        string? studentId = "6601001",
        double score = 2.0,
        double maxScore = 3.0,
        int correctCount = 2,
        int wrongCount = 0,
        int blankCount = 1,
        int multiMarkCount = 0,
        IReadOnlyList<string>? omrWarnings = null,
        IReadOnlyList<string>? gradedWarnings = null)
    {
        string tempPath = Path.Combine(Path.GetTempPath(), "WpfAnswerSheetTests", fileName);

        GradedSheetResult gradedResult = CreateSampleGradedResult(
            sourceFileName: fileName,
            studentId: studentId,
            subjectCode: "CS101",
            score: score,
            maxScore: maxScore,
            correctCount: correctCount,
            wrongCount: wrongCount,
            blankCount: blankCount,
            multiMarkCount: multiMarkCount,
            warnings: gradedWarnings);

        dynamic omrResult = CreateSampleOmrResult(omrWarnings);

        return new SheetBatchItem(
            FilePath: tempPath,
            FileName: fileName,
            OmrResult: omrResult,
            GradedResult: gradedResult);
    }

    private static Type? ResolveReviewIssueItemType(BatchGradingViewModel vm)
    {
        PropertyInfo? issuesProp = vm.GetType().GetProperty("ReviewIssues");
        Type? collectionType = issuesProp?.PropertyType;

        if (collectionType is null)
            return null;

        if (collectionType.IsGenericType)
        {
            return collectionType.GetGenericArguments().FirstOrDefault();
        }

        Type? iEnumerableInterface = collectionType
            .GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));

        return iEnumerableInterface?.GetGenericArguments().FirstOrDefault();
    }

    private static object? CreateSampleReviewIssue(Type issueType, int questionNumber = 1, string? overrideChoice = "A")
    {
        object? instance = null;

        try
        {
            ConstructorInfo? ctor = issueType
                .GetConstructors()
                .OrderBy(c => c.GetParameters().Length)
                .FirstOrDefault();

            if (ctor is not null)
            {
                object?[] args = ctor.GetParameters()
                    .Select(p =>
                    {
                        Type pt = Nullable.GetUnderlyingType(p.ParameterType) ?? p.ParameterType;

                        if (pt == typeof(int)) return (object)questionNumber;
                        if (pt == typeof(double)) return (object)1.0;
                        if (pt == typeof(bool)) return (object)false;
                        if (pt == typeof(string)) return (object?)"BLANK";

                        if (pt == typeof(List<string>) ||
                            pt == typeof(IReadOnlyList<string>) ||
                            pt == typeof(IEnumerable<string>) ||
                            pt == typeof(ICollection<string>) ||
                            pt == typeof(IList<string>))
                        {
                            return (object)new List<string> { "A", "B", "C", "D", "E" };
                        }

                        if (pt.IsArray)
                        {
                            Type elemType = pt.GetElementType() ?? typeof(object);
                            return Array.CreateInstance(elemType, 0);
                        }

                        if (pt.IsValueType)
                        {
                            return Activator.CreateInstance(pt);
                        }

                        return null;
                    })
                    .ToArray();

                instance = ctor.Invoke(args);
            }
            else
            {
                instance = RuntimeHelpers.GetUninitializedObject(issueType);
            }
        }
        catch (TargetInvocationException tie) when (tie.InnerException is not null)
        {
            throw tie.InnerException;
        }

        if (instance is null)
            return null;

        PropertyInfo? qNumProp = issueType.GetProperty("QuestionNumber");
        if (qNumProp is not null && qNumProp.CanWrite && qNumProp.PropertyType == typeof(int))
        {
            qNumProp.SetValue(instance, questionNumber);
        }

        SetOverrideChoice(instance, overrideChoice);
        return instance;
    }

    private static void SetOverrideChoice(object issue, string? choice)
    {
        PropertyInfo? prop = issue.GetType().GetProperty("OverrideChoice");
        if (prop is not null && prop.CanWrite)
        {
            prop.SetValue(issue, choice);
        }
    }

    private static string? GetOverrideChoice(object issue)
    {
        PropertyInfo? prop = issue.GetType().GetProperty("OverrideChoice");
        return prop?.GetValue(issue)?.ToString();
    }

    private static void RunOnSta(Action action)
    {
        Exception? capturedException = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            catch (Exception ex)
            {
                capturedException = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (capturedException is not null)
        {
            throw new AggregateException(capturedException);
        }
    }

    [Fact]
    public void BatchResultRowViewModel_ShouldInitializeWithDefaultUnreviewedState()
    {
        SheetBatchItem item = CreateSampleBatchItem("scan_01.png", "660001");

        var row = new BatchResultRowViewModel(item);

        Assert.Equal("scan_01.png", row.FileName);
        Assert.Same(item, row.Item);
        Assert.Same(item.GradedResult, row.GradedResult);
        Assert.False(row.IsReviewed);
        Assert.Equal("ผลเดิม", row.ReviewStatusText);
    }

    [Fact]
    public void BatchResultRowViewModel_ShouldRaisePropertyChanged_WhenReviewStatusOrItemUpdates()
    {
        SheetBatchItem initialItem = CreateSampleBatchItem("scan_01.png", score: 2.0);
        SheetBatchItem updatedItem = CreateSampleBatchItem("scan_01.png", score: 3.0, correctCount: 3, blankCount: 0);

        var row = new BatchResultRowViewModel(initialItem);
        var raisedProperties = new List<string>();
        row.PropertyChanged += (_, args) =>
        {
            if (!string.IsNullOrWhiteSpace(args.PropertyName))
            {
                raisedProperties.Add(args.PropertyName);
            }
        };

        row.Item = updatedItem;
        row.IsReviewed = true;
        row.ReviewStatusText = "แก้แล้ว (1 ข้อ)";

        Assert.Contains(nameof(BatchResultRowViewModel.Item), raisedProperties);
        Assert.Contains(nameof(BatchResultRowViewModel.FileName), raisedProperties);
        Assert.Contains(nameof(BatchResultRowViewModel.GradedResult), raisedProperties);
        Assert.Contains(nameof(BatchResultRowViewModel.IsReviewed), raisedProperties);
        Assert.Contains(nameof(BatchResultRowViewModel.ReviewStatusText), raisedProperties);
        Assert.True(row.IsReviewed);
        Assert.Equal("แก้แล้ว (1 ข้อ)", row.ReviewStatusText);
        Assert.Equal(3.0, row.GradedResult.Score);
    }

    [Fact]
    public void SelectedSheetWarnings_ShouldExposeWarningsAndNotify_WhenSelectedBatchItemChanges()
    {
        RunOnSta(() =>
        {
            var vm = new BatchGradingViewModel(new BatchGradingService());
            var warningEvents = new List<string>();
            vm.PropertyChanged += (_, args) =>
            {
                if (!string.IsNullOrWhiteSpace(args.PropertyName))
                {
                    warningEvents.Add(args.PropertyName);
                }
            };

            Assert.False(vm.HasSelectedSheetWarnings);
            Assert.Empty(vm.SelectedSheetWarnings);
            Assert.Equal("ไม่มีคำเตือน (Warnings) สำหรับแผ่นที่เลือก", vm.SelectedSheetWarningsText);

            SheetBatchItem sheetWithWarnings = CreateSampleBatchItem(
                fileName: "rotated_sheet.png",
                omrWarnings: ["Image auto-corrected upside-down (180 deg).", "Duplicate warning"],
                gradedWarnings: ["Duplicate warning", "Missing 1 corner marker"]);

            vm.SelectedBatchItem = sheetWithWarnings;

            Assert.True(vm.HasSelectedSheetWarnings);
            Assert.Equal(3, vm.SelectedSheetWarnings.Count);
            Assert.Contains("Image auto-corrected upside-down (180 deg).", vm.SelectedSheetWarnings);
            Assert.Contains("Missing 1 corner marker", vm.SelectedSheetWarnings);
            Assert.StartsWith("คำเตือนของแผ่นที่เลือก:", vm.SelectedSheetWarningsText);
            Assert.Contains(nameof(BatchGradingViewModel.SelectedSheetWarnings), warningEvents);
            Assert.Contains(nameof(BatchGradingViewModel.HasSelectedSheetWarnings), warningEvents);
            Assert.Contains(nameof(BatchGradingViewModel.SelectedSheetWarningsText), warningEvents);
        });
    }

    [Fact]
    public void ClearFilesCommand_ShouldResetBatchRowsReviewIssuesAndWarnings()
    {
        RunOnSta(() =>
        {
            var vm = new BatchGradingViewModel(new BatchGradingService());
            SheetBatchItem item = CreateSampleBatchItem(
                fileName: "sheet_clear.png",
                omrWarnings: ["Upside-down detected"],
                gradedWarnings: ["Upside-down detected"]);

            vm.ScanFilePaths.Add(item.FilePath);
            vm.BatchResults.Add(item);
            vm.BatchResultRows.Add(new BatchResultRowViewModel(item)
            {
                IsReviewed = true,
                ReviewStatusText = "แก้แล้ว (1 ข้อ)"
            });
            vm.SelectedBatchItem = item;

            Assert.True(vm.HasSelectedSheetWarnings);
            Assert.Single(vm.BatchResultRows);

            Assert.True(vm.ClearFilesCommand.CanExecute(null));
            vm.ClearFilesCommand.Execute(null);

            Assert.Empty(vm.ScanFilePaths);
            Assert.Empty(vm.BatchResults);
            Assert.Empty(vm.BatchResultRows);
            Assert.Empty(vm.ReviewIssues);
            Assert.Null(vm.SelectedBatchItem);
            Assert.Null(vm.SelectedBatchRow);
            Assert.False(vm.HasSelectedSheetWarnings);
            Assert.Equal("ไม่มีคำเตือน (Warnings) สำหรับแผ่นที่เลือก", vm.SelectedSheetWarningsText);
        });
    }

    [Fact]
    public void ClearSelectedOverrideCommand_ShouldClearOverrideChoiceOnSelectedIssue()
    {
        RunOnSta(() =>
        {
            var vm = new BatchGradingViewModel(new BatchGradingService());
            SheetBatchItem item = CreateSampleBatchItem("sheet_override_1.png");
            vm.SelectedBatchItem = item;

            Type? issueType = ResolveReviewIssueItemType(vm);
            Assert.NotNull(issueType);

            object? issue1 = CreateSampleReviewIssue(issueType!, questionNumber: 1, overrideChoice: "B");
            object? issue2 = CreateSampleReviewIssue(issueType!, questionNumber: 2, overrideChoice: "C");
            Assert.NotNull(issue1);
            Assert.NotNull(issue2);

            dynamic dIssues = vm.ReviewIssues;
            dIssues.Add((dynamic)issue1!);
            dIssues.Add((dynamic)issue2!);

            PropertyInfo? selectedIssueProp = vm.GetType().GetProperty("SelectedReviewIssue");
            Assert.NotNull(selectedIssueProp);
            selectedIssueProp!.SetValue(vm, issue1);

            Assert.True(vm.ClearSelectedOverrideCommand.CanExecute(null));
            vm.ClearSelectedOverrideCommand.Execute(null);

            string? clearedChoice = GetOverrideChoice(issue1!);
            string? untouchedChoice = GetOverrideChoice(issue2!);

            Assert.True(string.IsNullOrEmpty(clearedChoice));
            Assert.Equal("C", untouchedChoice);
        });
    }

    [Fact]
    public void ClearAllOverridesForSheetCommand_ShouldClearOverrideChoicesOnAllIssuesInSheet()
    {
        RunOnSta(() =>
        {
            var vm = new BatchGradingViewModel(new BatchGradingService());
            SheetBatchItem item = CreateSampleBatchItem("sheet_override_all.png");
            vm.SelectedBatchItem = item;

            Type? issueType = ResolveReviewIssueItemType(vm);
            Assert.NotNull(issueType);

            object? issue1 = CreateSampleReviewIssue(issueType!, questionNumber: 1, overrideChoice: "A");
            object? issue2 = CreateSampleReviewIssue(issueType!, questionNumber: 2, overrideChoice: "D");
            Assert.NotNull(issue1);
            Assert.NotNull(issue2);

            dynamic dIssues = vm.ReviewIssues;
            dIssues.Add((dynamic)issue1!);
            dIssues.Add((dynamic)issue2!);

            Assert.True(vm.ClearAllOverridesForSheetCommand.CanExecute(null));
            vm.ClearAllOverridesForSheetCommand.Execute(null);

            Assert.True(string.IsNullOrEmpty(GetOverrideChoice(issue1!)));
            Assert.True(string.IsNullOrEmpty(GetOverrideChoice(issue2!)));
        });
    }
}