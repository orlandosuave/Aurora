// SPDX-License-Identifier: GPL-2.0-or-later
namespace RazerHidResearch;

internal static class FramePolicy
{
    internal static bool IsCompleteFrame(Endpoint endpoint, IReadOnlyList<byte[]> reports)
    {
        int rows = endpoint.Pid == 0x0203 ? 6 : 1;
        if (!endpoint.Supported || reports.Count != rows + 1 ||
            reports.Any(report => !IsVolatileFrame(endpoint, report))) return false;
        for (int row = 0; row < rows; row++)
        {
            var report = reports[row];
            if (endpoint.Pid == 0x0203 && (report[8] != 11 || report[10] != row)) return false;
            if (endpoint.Pid == 0x0067 && report[8] != 3) return false;
        }
        return reports[rows][8] == (endpoint.Pid == 0x0203 ? 10 : 2);
    }

    // Strictly recognize the two verified volatile frame formats. Never forward
    // arbitrary HID commands, persistent storage commands or firmware operations.
    internal static bool IsVolatileFrame(Endpoint endpoint, byte[] report)
    {
        if (!endpoint.Supported || report.Length != 91 || report[0] != 0 ||
            report[1] != 0 || report[2] != 0x3f || report[3] != 0 || report[4] != 0 ||
            report[5] != 0 || report[90] != 0) return false;
        byte crc = 0;
        for (int i = 3; i < 89; i++) crc ^= report[i];
        if (crc != report[89]) return false;
        int used;
        if (endpoint.Pid == 0x0203 && report[7] == 3 && report[8] == 11 &&
            report[6] == 70 && report[9] == 255 && report[10] < 6 && report[11] == 0 && report[12] == 21)
            used = 79;
        else if (endpoint.Pid == 0x0203 && report[7] == 3 && report[8] == 10 &&
            report[6] == 2 && report[9] == 5 && report[10] == 0)
            used = 11;
        else if (endpoint.Pid == 0x0067 && report[7] == 15 && report[8] == 3 &&
            report[6] == 14 && report[9] == 0 && report[10] == 0 && report[11] == 0 &&
            report[12] == 0 && report[13] == 2)
            used = 23;
        else if (endpoint.Pid == 0x0067 && report[7] == 15 && report[8] == 2 &&
            report[6] == 12 && report[9] == 0 && report[10] == 0 && report[11] == 8)
            used = 12;
        else return false;
        for (int i = used; i < 89; i++) if (report[i] != 0) return false;
        return true;
    }
}
