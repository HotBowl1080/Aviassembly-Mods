using System;

namespace MachWorks.BackCountryOperations;

[Flags]
internal enum ValleyProgress
{
	None = 0,
	FirstSupply = 1,
	LoadedSupply = 2,
	WindRunwayRepair = 0x10,
	FarmGearCheck = 0x20,
	MaplewoodDrains = 0x40,
	PumpReturn = 0x80,
	BaseBriefed = 0x800,
	WindBriefed = 0x1000,
	WorkshopBriefed = 0x2000,
	BatteryPickupBriefed = 0x4000,
	RepairDispatchBriefed = 0x8000,
	QuakeDamageObserved = 0x10000,
	HospitalRadioHeard = 0x20000,
	RepairRadioHeard = 0x40000,
	RecoveryDispatch = 0x80000,
	WeatherReopened = 0x100000,
	HospitalReopened = 0x200000,
	BaseReopened = 0x400000,
	FarmReopened = 0x800000,
	LumberReopened = 0x1000000,
	SpringReopened = 0x2000000,
	BaseLighting = 0x8000000,
	SpringLighting = 0x10000000,
	MaplewoodLighting = 0x20000000,
	FarmSurveyRecorded = 0x40000000,
	All = FirstSupply | LoadedSupply | WindRunwayRepair | FarmGearCheck | MaplewoodDrains | PumpReturn | BaseBriefed | WindBriefed | WorkshopBriefed | BatteryPickupBriefed | RepairDispatchBriefed | QuakeDamageObserved | HospitalRadioHeard | RepairRadioHeard | RecoveryDispatch | WeatherReopened | HospitalReopened | BaseReopened | FarmReopened | LumberReopened | SpringReopened | BaseLighting | SpringLighting | MaplewoodLighting | FarmSurveyRecorded
}
