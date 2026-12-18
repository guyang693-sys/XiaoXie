// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Runtime.InteropServices;

namespace XiaoXie
{
    internal static class NotificationStateProbe
    {
        private const int QunsBusy = 2;
        private const int QunsD3dFullScreen = 3;
        private const int QunsPresentationMode = 4;

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int state);

        public static bool ShouldYield()
        {
            try
            {
                int state;
                return SHQueryUserNotificationState(out state) == 0 && IsBlockingState(state);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsBlockingState(int state)
        {
            return state == QunsBusy || state == QunsD3dFullScreen || state == QunsPresentationMode;
        }
    }
}
