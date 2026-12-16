using System;

namespace Pentair.IntelliCenter
{
    public class UshortEventArgs : EventArgs
    {
        public ushort Value { get; set; }

        public UshortEventArgs() { }
        public UshortEventArgs(ushort value) { Value = value; }
    }

    public class StringEventArgs : EventArgs
    {
        public string Value { get; set; }

        public StringEventArgs() { Value = string.Empty; }
        public StringEventArgs(string value) { Value = value ?? string.Empty; }
    }

    public class AirTempEventArgs : EventArgs
    {
        public short TempValue { get; set; }
        public string StatusText { get; set; }

        public AirTempEventArgs() { StatusText = string.Empty; }
        public AirTempEventArgs(short tempValue, string statusText)
        {
            TempValue = tempValue;
            StatusText = statusText ?? string.Empty;
        }
    }

    public class IndexedItemEventArgs : EventArgs
    {
        public ushort Index { get; set; }
        public ushort UshortValue { get; set; }
        public string StringValue { get; set; }

        public IndexedItemEventArgs() { StringValue = string.Empty; }
        public IndexedItemEventArgs(ushort index, ushort ushortValue, string stringValue)
        {
            Index = index;
            UshortValue = ushortValue;
            StringValue = stringValue ?? string.Empty;
        }
    }

    public class BodyEventArgs : EventArgs
    {
        public ushort BodyId { get; set; }
        public ushort UshortData { get; set; }
        public string StringData { get; set; }
        public ushort HeaterMode { get; set; }

        public string BodyName { get; set; }
        public ushort LoTmp { get; set; }
        public ushort HiTmp { get; set; }
        public string HtMode { get; set; }
        public string SrcType { get; set; }
        public ushort SelectedHeater { get; set; }

        public ushort ChlorAssigned { get; set; }
        public string ChlorName { get; set; }
        public ushort ChemAssigned { get; set; }
        public string ChemName { get; set; }

        private string[] _heaterNames = new string[0];
        private ushort[] _heaterSupportsMode = new ushort[0];

        public BodyEventArgs()
        {
            StringData = string.Empty;
            BodyName = string.Empty;
            HtMode = string.Empty;
            SrcType = string.Empty;
            ChlorName = string.Empty;
            ChemName = string.Empty;
        }

        public void SetHeaters(string[] names, ushort[] supportsMode)
        {
            _heaterNames = names ?? new string[0];
            _heaterSupportsMode = supportsMode ?? new ushort[0];
        }

        public ushort GetNumberOfHeaters()
        {
            return (ushort)_heaterNames.Length;
        }

        public string GetHeaterName(ushort zeroBasedIndex)
        {
            if (zeroBasedIndex < _heaterNames.Length)
                return _heaterNames[zeroBasedIndex];
            return string.Empty;
        }

        public ushort GetHeaterSupportsMode(ushort zeroBasedIndex)
        {
            if (zeroBasedIndex < _heaterSupportsMode.Length)
                return _heaterSupportsMode[zeroBasedIndex];
            return 0;
        }
    }

    public class ChlorEventArgs : EventArgs
    {
        public ushort BodyId { get; set; }
        public ushort Prim { get; set; }
        public ushort Sec { get; set; }
        public ushort Salt { get; set; }
        public ushort SuperChlor { get; set; }
        public string Timeout { get; set; }

        public ushort ErrDevice { get; set; }
        public ushort ErrSaltLo { get; set; }
        public ushort ErrVeryLo { get; set; }
        public ushort ErrCurrent { get; set; }
        public ushort ErrVoltage { get; set; }
        public ushort ErrComms { get; set; }

        public ChlorEventArgs() { Timeout = string.Empty; }
    }

    public class ChemEventArgs : EventArgs
    {
        public ushort BodyId { get; set; }
        public ushort PhSet { get; set; }
        public ushort PhVal { get; set; }
        public ushort PhTnk { get; set; }
        public ushort PhFed { get; set; }
        public ushort PhTim { get; set; }
        public ushort PhVol { get; set; }

        public ushort OrpSet { get; set; }
        public ushort OrpVal { get; set; }
        public ushort OrpTnk { get; set; }
        public ushort OrpFed { get; set; }
        public ushort OrpTim { get; set; }
        public ushort OrpVol { get; set; }

        public ushort Calc { get; set; }
        public ushort Cyacid { get; set; }
        public ushort Alk { get; set; }
        public short SatIndex { get; set; }
        public ushort Salt { get; set; }
        public ushort WaterTemp { get; set; }

        public ushort ErrNoFlow { get; set; }
        public ushort ErrPhHi { get; set; }
        public ushort ErrPhLo { get; set; }
        public ushort ErrOrpHi { get; set; }
        public ushort ErrOrpLo { get; set; }
        public ushort ErrPhCont { get; set; }
        public ushort ErrOrpCont { get; set; }
        public ushort ErrProbe { get; set; }
        public ushort ErrPhLock { get; set; }
        public ushort ErrPhFed { get; set; }
        public ushort ErrOrpFed { get; set; }
        public ushort ErrInvalid { get; set; }
        public ushort ErrComms { get; set; }
        public ushort ErrRs485 { get; set; }
        public ushort ErrMemory { get; set; }
        public ushort ErrCalib { get; set; }

        public ChemEventArgs() { }
    }
}