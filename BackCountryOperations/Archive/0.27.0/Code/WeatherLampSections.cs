using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace MachWorks.BackCountryOperations;

internal sealed class WeatherLampSections
{
	private static FieldInfo sections;

	private static FieldInfo lamps;

	private static FieldInfo position;

	private static FieldInfo green;

	private static FieldInfo group;

	private static FieldInfo center;

	private static FieldInfo radius;

	private static FieldInfo offsets;

	private static MethodInfo release;

	private IList source;

	private IList result;

	private int revision;

	private readonly List<object> splitGroups = new List<object>();

	internal static void Configure(Type renderer)
	{
		sections = Field(AccessTools.Inner(renderer, "Layout"), "Sections");
		Type type = sections.FieldType.GetGenericArguments()[0];
		lamps = Field(type, "Lamps");
		Type elementType = lamps.FieldType.GetElementType();
		position = Field(elementType, "Position");
		green = Field(elementType, "Green");
		group = Field(type, "Group");
		center = Field(type, "Center");
		radius = Field(type, "Radius");
		offsets = Field(group.FieldType, "Offsets");
		release = AccessTools.DeclaredMethod(group.FieldType, "Release") ?? throw new MissingMethodException("Group.Release");
		static FieldInfo Field(Type type2, string name)
		{
			return AccessTools.DeclaredField(type2, name) ?? throw new MissingFieldException(type2.FullName, name);
		}
	}

	internal static IEnumerable<CodeInstruction> FilterDraw(IEnumerable<CodeInstruction> instructions)
	{
		MethodInfo filter = AccessTools.DeclaredMethod(typeof(ForestRunwayLighting), "WeatherSections");
		int matches = 0;
		foreach (CodeInstruction instruction in instructions)
		{
			yield return instruction;
			if (instruction.LoadsField(sections))
			{
				matches++;
				yield return new CodeInstruction(OpCodes.Ldarg_1);
				yield return new CodeInstruction(OpCodes.Call, filter);
				yield return new CodeInstruction(OpCodes.Castclass, sections.FieldType);
			}
		}
		if (matches != 1)
		{
			throw new InvalidOperationException("Weather section loop changed.");
		}
	}

	internal IList Filter(IList native, ForestLightOpenings openings)
	{
		int num = openings.Revision;
		if (source == native && revision == num)
		{
			return result;
		}
		Release();
		IList list = null;
		for (int i = 0; i < native.Count; i++)
		{
			object obj = native[i];
			Array array = (Array)lamps.GetValue(obj);
			if ((bool)green.GetValue(array.GetValue(0)))
			{
				list?.Add(obj);
				continue;
			}
			int num2 = 0;
			for (int j = 0; j < array.Length; j++)
			{
				if (!openings.Blocks(Position(array, j)))
				{
					continue;
				}
				if (list == null)
				{
					list = (IList)Activator.CreateInstance(native.GetType());
					for (int k = 0; k < i; k++)
					{
						list.Add(native[k]);
					}
				}
				if (j > num2)
				{
					list.Add(Slice(array, num2, j - num2));
				}
				num2 = j + 1;
			}
			if (num2 == 0)
			{
				list?.Add(obj);
			}
			else if (num2 < array.Length)
			{
				list.Add(Slice(array, num2, array.Length - num2));
			}
		}
		source = native;
		revision = num;
		return result = list ?? native;
	}

	private static Vector3 Position(Array array, int i)
	{
		return (Vector3)position.GetValue(array.GetValue(i));
	}

	private object Slice(Array original, int start, int count)
	{
		Array array = Array.CreateInstance(lamps.FieldType.GetElementType(), count);
		Array.Copy(original, start, array, 0, count);
		Vector3[] array2 = new Vector3[count];
		Vector3 vector = Position(array, 0);
		Vector3 zero = Vector3.zero;
		for (int i = 0; i < count; i++)
		{
			array2[i] = Position(array, i) - vector;
			zero += array2[i];
		}
		zero /= (float)count;
		float num = 0f;
		Vector3[] array3 = array2;
		foreach (Vector3 vector2 in array3)
		{
			num = Mathf.Max(num, (vector2 - zero).magnitude + 1f);
		}
		object obj = Activator.CreateInstance(group.FieldType, nonPublic: true);
		offsets.SetValue(obj, array2);
		splitGroups.Add(obj);
		object obj2 = Activator.CreateInstance(lamps.DeclaringType, nonPublic: true);
		lamps.SetValue(obj2, array);
		center.SetValue(obj2, vector + zero);
		radius.SetValue(obj2, num);
		group.SetValue(obj2, obj);
		return obj2;
	}

	internal void Release()
	{
		foreach (object splitGroup in splitGroups)
		{
			release.Invoke(splitGroup, null);
		}
		splitGroups.Clear();
		source = (result = null);
	}
}
