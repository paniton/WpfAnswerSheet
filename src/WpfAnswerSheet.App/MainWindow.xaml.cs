using DocumentFormat.OpenXml.Office2021.PowerPoint.Designer;
using System.Windows;
using WpfAnswerSheet.App.ViewModels;

namespace WpfAnswerSheet.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DesignerTab.DataContext = new SheetDesignerViewModel();
        BatchTab.DataContext = new BatchGradingViewModel();
    }
}