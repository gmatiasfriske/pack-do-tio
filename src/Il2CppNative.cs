using System;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;

namespace PackDoTio
{
    internal static class Native
    {
        [DllImport("GameAssembly.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        private static extern IntPtr il2cpp_class_get_field_from_name(IntPtr klass, string name);

        [DllImport("GameAssembly.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int il2cpp_field_get_offset(IntPtr field);

        internal static int Offset(Type type, string fieldName)
        {
            try
            {
                IntPtr klass = Il2CppClassPointerStore.GetNativeClassPointer(type);
                IntPtr field = il2cpp_class_get_field_from_name(klass, fieldName);
                return field == IntPtr.Zero ? -1 : il2cpp_field_get_offset(field);
            }
            catch
            {
                return -1;
            }
        }

        internal static float ReadFloat(IntPtr obj, int off)
        {
            return BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(obj + off)), 0);
        }

        internal static void WriteFloat(IntPtr obj, int off, float value)
        {
            Marshal.WriteInt32(obj + off, BitConverter.ToInt32(BitConverter.GetBytes(value), 0));
        }

        internal static int ReadInt(IntPtr obj, int off)
        {
            return Marshal.ReadInt32(obj + off);
        }

        internal static void WriteInt(IntPtr obj, int off, int value)
        {
            Marshal.WriteInt32(obj + off, value);
        }

        internal static IntPtr ReadRef(IntPtr obj, int off)
        {
            return Marshal.ReadIntPtr(obj + off);
        }
    }
}
