using System;
using System.Runtime.InteropServices;

namespace ApkShellext2.Interop {
    /// <summary>Raw vtable calls on shell COM pointers: no RCW, so no premature release.</summary>
    internal static class ComObject {
        //  IUnknown occupies slots 0..2 of every COM vtable, the first interface method is slot 3.
        internal const int SlotQueryInterface = 0;
        internal const int SlotAddRef = 1;
        internal const int SlotRelease = 2;
        internal const int FirstMethodSlot = 3;

        /// <summary>IUnknown::QueryInterface; on success the caller owns and must release ppv.</summary>
        internal static int QueryInterface(IntPtr instance, Guid iid, out IntPtr ppv) {
            if (instance == IntPtr.Zero) {
                ppv = IntPtr.Zero;
                return HResult.E_POINTER;
            }
            return Marshal.QueryInterface(instance, ref iid, out ppv);
        }

        /// <summary>IUnknown::AddRef; only needed when a pointer outlives the producing call.</summary>
        internal static uint AddRef(IntPtr instance) {
            if (instance == IntPtr.Zero) {
                return 0;
            }
            return (uint)Marshal.AddRef(instance);
        }

        /// <summary>IUnknown::Release; the pointer is invalid afterwards either way.</summary>
        internal static int Release(IntPtr instance) {
            if (instance == IntPtr.Zero) {
                return 0;
            }
            return Marshal.Release(instance);
        }

        /// <summary>Releases and clears the pointer so a double release cannot happen.</summary>
        internal static void SafeRelease(ref IntPtr instance) {
            IntPtr value = instance;
            instance = IntPtr.Zero;
            if (value != IntPtr.Zero) {
                Marshal.Release(value);
            }
        }

        /// <summary>Function pointer at a vtable slot; 0..2 are IUnknown, 3 is the first method.</summary>
        internal static IntPtr GetSlotPointer(IntPtr instance, int slot) {
            if (instance == IntPtr.Zero) {
                throw new ArgumentNullException(nameof(instance));
            }
            if (slot < 0) {
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "A vtable slot cannot be negative.");
            }
            IntPtr vtable = Marshal.ReadIntPtr(instance);
            if (vtable == IntPtr.Zero) {
                throw new InvalidOperationException("The COM object has a null vtable pointer.");
            }
            IntPtr method = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
            if (method == IntPtr.Zero) {
                throw new NotSupportedException("Vtable slot " + slot + " is empty; the interface version is older than the declaration.");
            }
            return method;
        }

        /// <summary>Binds a vtable slot to a Winapi delegate with the exact method signature.</summary>
        internal static T GetDelegate<T>(IntPtr instance, int slot) where T : Delegate {
            IntPtr method = GetSlotPointer(instance, slot);
            return (T)Marshal.GetDelegateForFunctionPointer(method, typeof(T));
        }
    }
}
