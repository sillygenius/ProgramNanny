using Robim.Execution.ProfileCutting.WaiGaoQiao;
using RP.Log;
using System.Collections.ObjectModel;
using System.Windows;
using static Robim.Execution.ProfileCutting.WaiGaoQiao.NestWorkflow;
using ILogger = RP.Log.ILogger;
using MessageBox = System.Windows.MessageBox;
using PrimerRemovalOffsetViewModel = Robim.Execution.ProfileCutting.WaiGaoQiao.NestWorkflow.PrimerRemovalCompensation;
namespace Robim.Execution.Test
{
    public partial class PrimerRemovalCompensationEditWindow : Window
    {
        private static ILogger log = LogManager.GetLogger(typeof(PrimerRemovalCompensationEditWindow));
        private ObservableCollection<PrimerRemovalOffsetViewModel> compensationTable;
        private NestWorkflow wgqInst;

        public ObservableCollection<PrimerRemovalOffsetViewModel> CompensationTable
        {
            get { return compensationTable; }
            set { compensationTable = value; }
        }

        public PrimerRemovalCompensationEditWindow()
        {
            InitializeComponent();
            var wfInst = Robim.Execution.ProfileCutting.NestWorkflow.Instance;
            wgqInst = wfInst as NestWorkflow;
            
            compensationTable = new ObservableCollection<PrimerRemovalOffsetViewModel>();
            this.DataContext = this;
            LoadCompensationData();
        }

        private void LoadCompensationData()
        {
            try
            {
                if (wgqInst == null)
                {
                    log.Error("获取NestWorkflow实例失败。");
                    MessageBox.Show("获取NestWorkflow实例失败。", "错误");
                    return;
                }

                bool bRet = wgqInst.LoadPrimerRemovalCompensationTable();
                if (bRet)
                {
                    compensationTable.Clear();
                    foreach (var item in wgqInst.PrimerRemovalCompensationTable)
                    {
                        compensationTable.Add(item);
                        //compensationTable.Add(new PrimerRemovalOffsetViewModel
                        //{
                        //    Name = item.Name,
                        //    FullName = item.FullName,
                        //    Angle = item.Angle,
                        //    X = item.X,
                        //    Z = item.Z
                        //});
                    }
                    log.Info($"去底漆补偿数据加载成功，共{wgqInst.PrimerRemovalCompensationTable.Count}条记录。");
                    //MessageBox.Show($"加载成功，共{wgqInst.PrimerRemovalCompensationTable.Count}条记录。", "加载成功");
                }
                else
                {
                    log.Error($"读取去底漆补偿数据失败。");
                    //MessageBox.Show("读取配置失败，请检查文件是否存在。", "加载失败");
                }
            }
            catch (Exception ex)
            {
                log.Error($"加载去底漆补偿数据出错: {ex.Message}");
                MessageBox.Show($"加载失败: {ex.Message}", "错误");
            }
        }

        private void SaveCompensationData()
        {
            try
            {
                if (wgqInst == null)
                {
                    log.Error("获取NestWorkflow实例失败。");
                    MessageBox.Show("获取NestWorkflow实例失败。", "错误");
                    return;
                }

                wgqInst.PrimerRemovalCompensationTable.Clear();
                foreach (var item in compensationTable)
                {
                    wgqInst.PrimerRemovalCompensationTable.Add(item);
                    //wgqInst.PrimerRemovalCompensationTable.Add(new NestWorkflow.PrimerRemovalCompensation
                    //{
                    //    //Name = item.Name,
                    //    //FullName = item.FullName,
                    //    Pattern = item.Pattern,
                    //    Angle = item.Angle,
                    //    X = item.X,
                    //    Z = item.Z
                    //});
                }

                bool bRet = wgqInst.SavePrimerRemovalCompensationTable();
                if (bRet)
                {
                    log.Info($"去底漆补偿数据保存成功，共{wgqInst.PrimerRemovalCompensationTable.Count}条记录。");
                    //MessageBox.Show($"保存成功，共{wgqInst.PrimerRemovalCompensationTable.Count}条记录。", "保存成功");
                }
                else
                {
                    log.Error($"保存去底漆补偿数据失败。");
                    MessageBox.Show("保存失败，请检查文件权限。", "保存失败");
                }
            }
            catch (Exception ex)
            {
                log.Error($"保存去底漆补偿数据出错: {ex.Message}");
                MessageBox.Show($"保存失败: {ex.Message}", "错误");
            }
        }

        private void OnButtonLoad(object sender, RoutedEventArgs e)
        {
            LoadCompensationData();
        }

        private void OnButtonSave(object sender, RoutedEventArgs e)
        {
            SaveCompensationData();
        }

        private void OnButtonRefresh(object sender, RoutedEventArgs e)
        {
            LoadCompensationData();
        }

        private void OnButtonClose(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
        protected override void OnClosed(EventArgs e)
        {
            SaveCompensationData();
            base.OnClosed(e);
        }
    }

    /// <summary>
    /// ViewModel for PrimerRemovalOffset to support data binding
    /// </summary>
    public class PrimerRemovalOffsetViewModel2
    {
        public string Name { get; set; }
        public string FullName { get; set; }
        public float Angle { get; set; }
        public float X { get; set; }
        public float Z { get; set; }
    }

    //public class PrimerRemovalOffsetViewModel: PrimerRemovalCompensation
    //{
    //}
}
