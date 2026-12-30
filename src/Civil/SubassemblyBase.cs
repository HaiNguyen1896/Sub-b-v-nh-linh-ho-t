using System;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.Runtime;

namespace BuVenhMoRong.Civil
{
    /// <summary>
    /// Bốn phương thức public mà Civil 3D gọi theo tên trên mọi subassembly .NET.
    /// (SATemplate của Autodesk là mã mẫu VB trong C3DStockSubassemblies, không phải lớp của API.)
    /// </summary>
    public abstract class SubassemblyBase
    {
        public void GetLogicalNames() => Run(OnGetLogicalNames);
        public void GetInputParameters() => Run(OnGetInputParameters);
        public void GetOutputParameters() => Run(OnGetOutputParameters);
        public void Draw() => Run(OnDraw);

        protected virtual void OnGetLogicalNames(CorridorState cs) { }
        protected virtual void OnGetInputParameters(CorridorState cs) { }
        protected virtual void OnGetOutputParameters(CorridorState cs) { }
        protected abstract void OnDraw(CorridorState cs);

        private static void Run(Action<CorridorState> body)
        {
            CorridorState cs = null;
            try
            {
                cs = CivilApplication.ActiveDocument.CorridorState;
                body(cs);
            }
            catch (Exception ex)
            {
                // Không để exception lọt ra ngoài: sẽ làm hỏng lượt rebuild corridor.
                cs?.RecordError(CorridorError.Failure, CorridorErrorLevel.Severe, ex.Message, ex.Source ?? "BuVenhMoRong", true);
            }
        }
    }
}
