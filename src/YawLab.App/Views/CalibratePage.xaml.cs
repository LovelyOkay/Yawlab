using System.Windows.Controls;
using YawLab.ViewModels;

namespace YawLab.Views
{
    public partial class CalibratePage : Page
    {
        public CalibratePage(CalibrationViewModel viewModel)
        {
            DataContext = viewModel;
            InitializeComponent();
            Loaded += (sender, e) => viewModel.RefreshSummaries();
        }
    }
}
