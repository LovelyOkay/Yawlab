using System.Windows.Controls;
using YawLab.ViewModels;

namespace YawLab.Views
{
    public partial class ConvertPage : Page
    {
        public ConvertPage(ConvertViewModel viewModel)
        {
            DataContext = viewModel;
            InitializeComponent();
        }
    }
}
