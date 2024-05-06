using RDPC = Robim.Data.Process.Cutting;
using System.Diagnostics;
using System.Reflection.Emit;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Microsoft.Extensions.DependencyInjection;
using Robim.Data;
using Robim.Data.Device;
using System.Windows.Threading;
using Robim.Execution.Workflow;

namespace Robim.Execution.Test
{

    public class 工单解析
    {
        public string 工单号;
        public float 型材宽度;
        public float 型材宽度误差范围;
        public float 型材高度;
        public float 型材高度误差范围;
        public float 型材长度;
        public float 型材长度误差范围;
        public int 零件数量;
    }

    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {

        Robim.Service.CommonServer commonServer_ = new Service.CommonServer();
        Robim.Execution.ProfileCutting.CuttingProcessTestService cuttingProcessTestService_ = new ProfileCutting.CuttingProcessTestService();
        public MainWindow()
        {
            InitializeComponent();

            bool i1 = typeof(Robim.Data.Process.Process).IsAssignableTo(typeof(Google.Protobuf.IMessage));
            bool i2 = typeof(Robim.Data.Process.Process).IsAssignableFrom(typeof(Google.Protobuf.IMessage));
            bool i3 = typeof(Robim.Data.Process.Process).IsAssignableTo(typeof(Robim.Device.IDevice));
            int a = 0;

            //Robim.Service.CommonServer commonServer = new Service.CommonServer();
            //Robim.Execution.ProfileCutting.CuttingProcessClient cuttingProcessClient = new ProfileCutting.CuttingProcessClient();
            //commonServer.AdvertiseInterface<Process.Cutting.ICuttingService, Robim.Execution.ProfileCutting.CuttingProcessClient>(cuttingProcessClient);

            commonServer_.AdvertiseInterface<Process.Cutting.ICuttingService> (cuttingProcessTestService_);

            commonServer_.Start(9527);
        }

        Robim.Device.PLC.PLC plc = null;
        private void OnButtonOPC_Test_Click(object sender, RoutedEventArgs e)
        {
            var s = new 工单解析()
            {
                工单号 = "abc123XXX",
                型材宽度 = 100,
                型材宽度误差范围 = 10,
                型材高度 = 10,
                型材高度误差范围 = 1,
                型材长度 = 1000,
                型材长度误差范围 = 10,
                零件数量 = 5
            };

            plc = new Device.PLC.PLC()
            {
                Address = "opc.tcp://192.168.5.10:4840",
            };

            bool success = plc.Connect();
            success = plc.WriteStruct("ns=3;s=\"RobimCut_Communication\".\"PC-PLC\".\"工单信息\"[0]", s);
            plc.Subscribe("ns=3;s=\"RobimCut_Communication\".\"PC-PLC\".\"工单信息\"[0].\"工单号\"");
            plc.OnSubscription += Plc_OnSubscription;
        }

        private void Plc_OnSubscription(string key, string nodeId, object newValue)
        {
            //Dispatcher.CurrentDispatcher()
            this.Dispatcher.Invoke(new Action(() => {
                TextValue.Text = newValue.ToString();
            }));
            
        }

        private void OnButtonTest_Click(object sender, RoutedEventArgs e)
        {
            //this.MouseEnter
            Robim.Device.DeviceManager deviceManager = new Device.DeviceManager();
            Robim.Device.Robot.Robot robot = new Device.Robot.Robot();
            robot.DeviceCommonData.ConnectionInfo = new Data.Device.ConnectionInfo
            {
                Address = "172.32.1.147",
                Port = 7000,
            };
            robot.Name = "robot";
            robot.ID = 1;
            var dd = robot.DeviceData;
            dd.Brand = "kuka";
            dd.Model = "kr210";
            dd.ExAxisCount = 1;
            dd.JointCount = 6;
            dd.UrdfFile = "JingHang.urdf";
            dd.OriginPosition.AddRange(new double[] { -42.16, -137, 134.56, 88.85, 55.92, -83.66, -4504.34 });
            dd.StartPosition.AddRange(new double[] { -42.16, -137, 134.56, 88.85, 55.92, -83.66, -4504.34 });
            dd.BaseNum = 15;
            dd.ToolNum = 15;
            dd.SignalTable.AddRange(new Robim.Data.Device.NamePair[]
            {
                new Data.Device.NamePair{ Name = "cut_status", Value="DI15"},
                new Data.Device.NamePair{ Name = "cut_power", Value="DO16"},
                new Data.Device.NamePair{ Name = "cut_status", Value="DI15"},
                new Data.Device.NamePair{ Name = "laser_dis", Value="laser_data_real"},
                new Data.Device.NamePair{ Name = "laser_start_vision", Value="DO6"},
                new Data.Device.NamePair{ Name = "laser_end_vision", Value="DO7"},
            });


            Robim.Device.PLC.PLC plc = new Device.PLC.PLC();
            plc.ID = 2;
            plc.Name = "plc";
            plc.DeviceCommonData.ConnectionInfo = new Data.Device.ConnectionInfo
            {
                Address = "opc.tcp://192.168.2.117:53530/OPCUA/SimulationServer",
            };

            //this.MouseDown
            deviceManager.AddDevice(robot);
            deviceManager.AddDevice(plc);

            deviceManager.SaveConfigFile(@"f:\device_cfg.json");
        }


        /// <summary>
        /// 生成动态类型
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="assemblyName">程序集名称</param>
        /// <returns></returns>
        private static TypeBuilder getTypeBuilder<T>()
        {
            // T类型所属的程序集名称
            AssemblyName assName = typeof(T).Assembly.GetName();
            // 动态程序集（Run表示该程序集只运行不保存）
            AssemblyBuilder assyBuilder = AssemblyBuilder.DefineDynamicAssembly(assName, AssemblyBuilderAccess.Run);
            // 在程序集中创建动态模块，模块名自定义
            ModuleBuilder modBuilder = assyBuilder.DefineDynamicModule("MyMod");
            // 动态类名
            String newTypeName = "User";
            // 动态类的属性，Class和Public
            TypeAttributes newTypeAttribute = TypeAttributes.Class | TypeAttributes.Public;
            // 动态类型的父类，这里不需要所以为null
            Type newTypeParent = null;
            // 动态类实现需要实现的接口
            Type[] newTypeInterfaces = new Type[] { typeof(T) };
            // 得到动态类型构建器
            return modBuilder.DefineType(newTypeName, newTypeAttribute, newTypeParent, newTypeInterfaces);
        }

        /// <summary>
        /// 完善类型信息并生成
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        public static Type BuildType<T>()
        {
            // 第一步得到的类型构建器
            var typeBuilder = getTypeBuilder<T>();
            // 获取类型的所有方法并遍历
            MethodInfo[] targetMethods = typeof(T).GetMethods();
            foreach (MethodInfo targetMethod in targetMethods)
            {
                // 只针对Public方法
                if (targetMethod.IsPublic)
                {
                    // 得到方法的各个参数的类型
                    ParameterInfo[] paramInfo = targetMethod.GetParameters();
                    // 方法的参数类型
                    Type[] paramType = new Type[paramInfo.Length];
                    for (int i = 0; i < paramInfo.Length; i++)
                    {
                        paramType[i] = paramInfo[i].ParameterType;
                    }
                    // 传入方法签名，得到方法构建器(方法名、方法属性、返回参数类型、方法参数类型)
                    MethodBuilder methodBuilder = typeBuilder.DefineMethod(targetMethod.Name, MethodAttributes.Public | MethodAttributes.Virtual, targetMethod.ReturnType, paramType);

                    // 要生成具体类，方法的实现是必不可少的，而方法的实现是通过Emit IL代码来产生的
                    // 得到IL生成器
                    ILGenerator ilGen = methodBuilder.GetILGenerator();
                    // 定义一个字符串（为了判断方法是否被调用）
                    ilGen.Emit(OpCodes.Ldstr, "我被调用了");
                    // 调用WriteLine函数
                    //ilGen.Emit(OpCodes.Call, typeof(Console).GetMethod("WriteLine", new Type[] { typeof(string) }));
                    ilGen.Emit(OpCodes.Call, typeof(Debug).GetMethod("WriteLine", new Type[] { typeof(string) }));
                    // 定义object类型的局部变量
                    LocalBuilder local = ilGen.DeclareLocal(typeof(object));
                    // 将索引为 0 的局部变量加载到栈的最顶层
                    ilGen.Emit(OpCodes.Ldloc_0, local);
                    // 判断是否需要返回值
                    if (methodBuilder.ReturnType == typeof(void))
                    {
                        ilGen.Emit(OpCodes.Pop);
                    }
                    else
                    {
                        // 判断返回类型是否是值类型
                        if (methodBuilder.ReturnType.IsValueType)
                        {
                            ilGen.Emit(OpCodes.Unbox_Any, methodBuilder.ReturnType);
                        }
                        else
                        {
                            // 强制转换变量为指定类型（返回值 类型）
                            ilGen.Emit(OpCodes.Castclass, methodBuilder.ReturnType);
                        }
                    }
                    // 返回
                    ilGen.Emit(OpCodes.Ret);
                }
            }
            return typeBuilder.CreateType();
        }

        // 自定义注入中间件
        public static IServiceCollection AddEmit<T>(IServiceCollection service)
        {
            // 生成的动态类型
            var type = BuildType<T>();
            // 继承的接口
            var itype = typeof(T);
            // 注入
            service.AddScoped(itype, type);
            return service;
        }

        // 自定义注入中间件
        public static T GetInterface<T>()
        {
            // 生成的动态类型
            var type = BuildType<T>();
            // 继承的接口
            var itype = typeof(T);

            var client = (T)Activator.CreateInstance(type);
            return client;
        }

        private async void OnButtonTestService_Click(object sender, RoutedEventArgs e)
        {
            var client = new Robim.Execution.ProfileCutting.CuttingProcessClient("localhost", 7979);
            string nestFile = @"F:\src\robim\web_cam\src\Robim.WebCam.Web\Dump\CuttingProcessClient\GetNestGeomeryAsync_in_240403_120117.json";
            Robim.Data.Process.Cutting.Nest nest = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Cutting.Nest>(nestFile);
            var retNest = await client.GetNestGeomeryAsync(nest);

            retNest.ToJsonFile("GetNestGeomeryAsyncRet.json");


            //var client = Robim.Service.InterfaceClient<Process.Cutting.ICuttingService>.CreateClient(
            //    "127.0.0.1", 9527);
            //bool isConnected = client.IsConnected();

            //var client = Robim.Service.InterfaceClient<Process.Cutting.ICuttingService>.CreateClient();
            ////bool isConnected = client.IsConnected();


            //Process.Cutting.ICuttingService iClient = client as Process.Cutting.ICuttingService;
            ////Process.Cutting.ICuttingService iClient = GetInterface<Process.Cutting.ICuttingService>();
            //RDPC.Nest nest = new RDPC.Nest();

            //try
            //{
            //    RDPC.Nest retNest = iClient.GenerateCuttingProcess(nest);
            //    string jsonStr = retNest.ToString();
            //}
            //catch (Exception ex)
            //{
            //    //Debug.WriteLine($"{isConnected}_{ex.ToString()}");
            //    Debug.WriteLine($"{ex.ToString()}");
            //}


        }

        Robim.Execution.ProfileCutting.MacroWorkflow MacroWorkflow = 
            new ProfileCutting.MacroWorkflow(new ProfileCutting.MacroContext(new RDPC.Macro()));
        private async void Button_Macro_Test_Click(object sender, RoutedEventArgs e)
        {
            Button btn = (Button)sender;
            string caption = btn.Content as string;

            //MacroWorkflow.

            ActivityResult activityResult = null;
            switch (caption)
            {
                case "推料":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.PushToCuttingPosition);
                    break;
                case "靠近":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.ApproachArm);
                    break;
                case "切割":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.Cut);
                    break;
                default:
                    break;
            }
        }
    }
}