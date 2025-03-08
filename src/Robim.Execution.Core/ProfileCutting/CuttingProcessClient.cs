using Google.Protobuf.WellKnownTypes;
using Robim.Data.Geometry;
using Robim.Data.Math;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Data.Service;
using Robim.Execution.Workflow;
using Robim.Process.Cutting;
using Robim.Service;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.ProfileCutting
{
    public class CuttingProcessClient : Robim.Service.InterfaceClient<Process.Cutting.ICuttingService>
        , Process.Cutting.ICuttingService, Process.Cutting.ICuttingProcessEdit, Process.Cutting.IPointLaserAdjustment
    {
        string DumpDir = @"Dump\CuttingProcessClient";
        public bool IsDumpData { get; set; } = true;

        public CuttingProcessClient(string ip, int port)
            : base(ip, port)
        {
            string currentPath = Environment.CurrentDirectory;
            DumpDir = Path.Combine(currentPath, DumpDir);
            if (!Directory.Exists(DumpDir))
            {
                var info = Directory.CreateDirectory(DumpDir);
            }
        }


        string GetDumpFilePath(string fileName)
        {
            string prefix = "";
            string postfix = "";
            string ext = Path.GetExtension(fileName);
            string name = Path.GetFileNameWithoutExtension(fileName);
            name = $"{name}_{DateTime.Now.ToString("yyMMdd_HHmmss")}";

            return Path.Combine(DumpDir, prefix + name + postfix + ext);
        }

        #region ICuttingService

        public Nest GetNestGeomery(Nest nest)
        {
            return DoCmd<Process.Cutting.ICuttingService, Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public async Task<Nest> GetNestGeomeryAsync(Nest nest)
        {
            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(nest, GetDumpFilePath("GetNestGeomeryAsync_in.json"), true);
            }

            //var curMethod = MethodBase.GetCurrentMethod();
            //return await DoCmdAsync<Process.Cutting.ICuttingService, Nest>(curMethod, nest);
            var r = await DoCmdAsync<Process.Cutting.ICuttingService, Nest>("GetNestGeomery", nest);

            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(r, GetDumpFilePath("GetNestGeomeryAsync_out.json"), true);
            }

            return r;
        }

        public Nest GenerateCuttingPath(Nest nest)
        {
            return DoCmd<Process.Cutting.ICuttingService, Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public async Task<Nest> GenerateCuttingPathAsync(Nest nest)
        {
            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(nest, GetDumpFilePath("GenerateCuttingPath_in.json"), true);
            }

            //var curMethod = MethodBase.GetCurrentMethod();
            //return await DoCmdAsync<Process.Cutting.ICuttingService, Nest>(curMethod, nest);
            var r = await DoCmdAsync<Process.Cutting.ICuttingService, Nest>("GenerateCuttingPath", nest);

            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(r, GetDumpFilePath("GenerateCuttingPath_out.json"), true);
            }

            return r;
        }

        public Nest GenerateCuttingProcess(Nest nest)
        {
            return DoCmd<Process.Cutting.ICuttingService, Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public async Task<Nest> GenerateCuttingProcessAsync(Nest nest)
        {
            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(nest, GetDumpFilePath("GenerateCuttingProcess_in.json"), true);
            }

            //var curMethod = MethodBase.GetCurrentMethod();
            //return await DoCmdAsync<Process.Cutting.ICuttingService, Nest>(curMethod, nest);
            var r = await DoCmdAsync<Process.Cutting.ICuttingService, Nest>("GenerateCuttingProcess", nest);

            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(r, GetDumpFilePath("GenerateCuttingProcess_out.json"), true);
            }

            return r;
        }

        #endregion ICuttingService


        #region ICuttingProcessEdit

        public Nest GenerateCuttingProcessSequenceBatch(Nest nest)
        {
            return DoCmd<Process.Cutting.ICuttingProcessEdit, Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public async Task<Nest> GenerateCuttingProcessSequenceBatchAsync(Nest nest)
        {
            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(nest, GetDumpFilePath("GenerateCuttingProcessSequenceBatch_in.json"),
                    true);
            }

            var r = await DoCmdAsync<Process.Cutting.ICuttingProcessEdit, Nest>("GenerateCuttingProcessSequenceBatch",
                nest);

            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(r, GetDumpFilePath("GenerateCuttingProcessSequenceBatch_out.json"), true);
            }

            return r;
        }

        public Nest DoEditSequenceBatch(Nest nest)
        {
            return DoCmd<Process.Cutting.ICuttingProcessEdit, Nest>(MethodBase.GetCurrentMethod(), nest);
        }

        public async Task<Nest> DoEditSequenceBatchAsync(Nest nest)
        {
            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(nest, GetDumpFilePath("DoEditSequenceBatch_in.json"), true);
            }

            var r = await DoCmdAsync<Process.Cutting.ICuttingProcessEdit, Nest>("DoEditSequenceBatch", nest);

            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(r, GetDumpFilePath("DoEditSequenceBatch_out.json"), true);
            }

            return r;
        }

        #endregion ICuttingProcessEdit

        #region IPointLaserAdjustment

        public ReturnType DoCmd<InterfaceType, ParamType, ReturnType>(string cmdName, ParamType param)
            where ParamType : Google.Protobuf.IMessage<ParamType>, new()
            where ReturnType : Google.Protobuf.IMessage<ReturnType>, new()
        {
            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(param, GetDumpFilePath($"{cmdName}_in.json"), true);
            }

            var r = DoCmd<InterfaceType, ReturnType>(cmdName, param);

            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(r, GetDumpFilePath($"{cmdName}_out.json"), true);
            }

            return r;
        }

        public async Task<ReturnType> DoCmdAsync<InterfaceType, ParamType, ReturnType>(string cmdName, ParamType param)
            where ParamType : Google.Protobuf.IMessage<ParamType>, new()
            where ReturnType : Google.Protobuf.IMessage<ReturnType>, new()
        {
            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(param, GetDumpFilePath($"{cmdName}_in.json"), true);
            }

            var r = await DoCmdAsync<InterfaceType, ReturnType>(cmdName, param);

            if (IsDumpData)
            {
                Robim.Data.Utility.ToJsonFile(r, GetDumpFilePath($"{cmdName}_out.json"), true);
            }

            return r;
        }

        public Int32Param SetCalibrationMatrix(Matrix3D matrix3D)
        {
            return DoCmd<IPointLaserAdjustment, Matrix3D, Int32Param>("SetCalibrationMatrix", matrix3D);
        }

        public async Task<Int32Param> SetCalibrationMatrixAsync(Matrix3D matrix3D)
        {
            return await DoCmdAsync<IPointLaserAdjustment, Matrix3D, Int32Param>("SetCalibrationMatrix", matrix3D);
        }

        public MeasurementWayPointList GetMeasurementWayPointList(BinaryParam macroExtraData)
        {
            return DoCmd<IPointLaserAdjustment, BinaryParam, MeasurementWayPointList>("GetMeasurementWayPointList",
                macroExtraData);
        }

        public async Task<MeasurementWayPointList> GetMeasurementWayPointListAsync(BinaryParam macroExtraData)
        {
            return await DoCmdAsync<IPointLaserAdjustment, BinaryParam, MeasurementWayPointList>(
                "GetMeasurementWayPointList", macroExtraData);
        }

        public MeasurementWayPointList GetOneFaceMeasurementWayPointList(BinaryParam macroExtraData)
        {
            return DoCmd<IPointLaserAdjustment, BinaryParam, MeasurementWayPointList>(
                "GetOneFaceMeasurementWayPointList", macroExtraData);
        }

        public async Task<MeasurementWayPointList> GetOneFaceMeasurementWayPointListAsync(BinaryParam macroExtraData)
        {
            return await DoCmdAsync<IPointLaserAdjustment, BinaryParam, MeasurementWayPointList>(
                "GetOneFaceMeasurementWayPointList", macroExtraData);
        }


        public Data.Process.Process AdjustProcess(AdjustProcessParam adjustProcessParam)
        {
            return DoCmd<IPointLaserAdjustment, AdjustProcessParam, Data.Process.Process>("AdjustProcess",
                adjustProcessParam);
        }

        public async Task<Data.Process.Process> AdjustProcessAsync(AdjustProcessParam adjustProcessParam)
        {
            return await DoCmdAsync<IPointLaserAdjustment, AdjustProcessParam, Data.Process.Process>("AdjustProcess",
                adjustProcessParam);
        }


        public Data.Process.Process PressureRollerCompensate(AdjustProcessParam adjustProcessParam)
        {
            return DoCmd<IPointLaserAdjustment, AdjustProcessParam, Data.Process.Process>("PressureRollerCompensate",
                adjustProcessParam);
        }

        public async Task<Data.Process.Process> PressureRollerCompensateAsync(AdjustProcessParam adjustProcessParam)
        {
            return await DoCmdAsync<IPointLaserAdjustment, AdjustProcessParam, Data.Process.Process>(
                "PressureRollerCompensate", adjustProcessParam);
        }

        public Data.Process.Process Test3LaserPointAdjustProcess(AdjustProcessParam adjustProcessParam)
        {
            return DoCmd<IPointLaserAdjustment, AdjustProcessParam, Data.Process.Process>(
                "Test3LaserPointAdjustProcess", adjustProcessParam);
        }

        public async Task<Data.Process.Process> Test3LaserPointAdjustProcessAsync(AdjustProcessParam adjustProcessParam)
        {
            return await DoCmdAsync<IPointLaserAdjustment, AdjustProcessParam, Data.Process.Process>(
                "Test3LaserPointAdjustProcess", adjustProcessParam);
        }

        public Data.Process.Process GetCompensationTransform(AdjustProcessParam adjustProcessParam)
        {
            return DoCmd<IPointLaserAdjustment, AdjustProcessParam, Data.Process.Process>("GetCompensationTransform",
                adjustProcessParam);
        }

        public async Task<Data.Process.Process> GetCompensationTransformAsync(AdjustProcessParam adjustProcessParam)
        {
            return await DoCmdAsync<IPointLaserAdjustment, AdjustProcessParam, Data.Process.Process>(
                "GetCompensationTransform", adjustProcessParam);
        }

        #endregion IPointLaserAdjustment
    }
}