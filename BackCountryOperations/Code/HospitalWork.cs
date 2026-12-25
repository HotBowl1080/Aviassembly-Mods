using System;

namespace MachWorks.BackCountryOperations;

[Flags]
internal enum HospitalWork
{
	None = 0,
	Patched = 0x1000000,
	KitAboard = 0x2000000,
	Recorded = 0x4000000,
	DispatchHeard = 0x8000000
}
