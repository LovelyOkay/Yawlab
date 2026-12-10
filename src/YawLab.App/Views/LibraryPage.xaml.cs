using System.Windows.Controls;
using YawLab.ViewModels;

namespace YawLab.Views
{
    public partial class LibraryPage : Page
    {
        public LibraryPage(LibraryViewModel viewModel)
        {
            DataContext = viewModel;
            InitializeComponent();
        }
    }
}
