using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class CEScanner : CInternalEquip, ScanList.Filter
{
    public enum ScanResult
    {
        SCAN_OUT_OF_RANGE = 0,
        SCAN_NO_POWER = 1,
        SCAN_OK = 2,
        SCAN_NO_TARGET = 4,
    }

    public ScanList scanList = new();
    public List<EquipDesc> scannedCargo = [];
    public ObjectType scannedTypes;
}
