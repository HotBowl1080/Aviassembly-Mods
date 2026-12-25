using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aviassembly.Atmosphere;

internal sealed class AircraftGateMask
{
	private readonly List<Renderer> renderers = new List<Renderer>();

	private readonly List<int> submeshes = new List<int>();

	private Transform owner;

	private float nextRefresh;

	private Material cutout;

	private CommandBuffer commands;

	internal RenderTexture Texture { get; private set; }

	internal bool Draw(Camera view, Transform aircraft)
	{
		if (!view || !aircraft)
		{
			return false;
		}
		if (!cutout)
		{
			Shader shader = Shader.Find("Hidden/Internal-Colored");
			if (!shader || !shader.isSupported)
			{
				return false;
			}
			cutout = new Material(shader)
			{
				hideFlags = HideFlags.HideAndDontSave,
				color = Color.clear
			};
			cutout.SetInt("_SrcBlend", 1);
			cutout.SetInt("_DstBlend", 0);
			cutout.SetInt("_Cull", 0);
			cutout.SetInt("_ZWrite", 0);
			commands = new CommandBuffer
			{
				name = "Aircraft silhouette for approach boxes"
			};
		}
		if (owner != aircraft || Time.unscaledTime >= nextRefresh)
		{
			owner = aircraft;
			nextRefresh = Time.unscaledTime + 0.5f;
			aircraft.GetComponentsInChildren(includeInactive: false, renderers);
			submeshes.Clear();
			foreach (Renderer renderer2 in renderers)
			{
				Mesh mesh = null;
				MeshFilter component;
				if (renderer2 is SkinnedMeshRenderer skinnedMeshRenderer)
				{
					mesh = skinnedMeshRenderer.sharedMesh;
				}
				else if (renderer2 is MeshRenderer && renderer2.TryGetComponent<MeshFilter>(out component))
				{
					mesh = component.sharedMesh;
				}
				submeshes.Add(mesh ? mesh.subMeshCount : 0);
			}
		}
		int num = Mathf.Max(1, (view.pixelWidth + 1) / 2);
		int num2 = Mathf.Max(1, (view.pixelHeight + 1) / 2);
		if (!Texture || Texture.width != num || Texture.height != num2)
		{
			if ((bool)Texture)
			{
				Texture.Release();
				Object.Destroy(Texture);
			}
			Texture = new RenderTexture(num, num2, 0, RenderTextureFormat.ARGB32)
			{
				name = "Approach aircraft silhouette",
				hideFlags = HideFlags.HideAndDontSave,
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp
			};
		}
		if (!Texture.IsCreated() && !Texture.Create())
		{
			return false;
		}
		commands.Clear();
		commands.SetRenderTarget(Texture);
		commands.ClearRenderTarget(clearDepth: false, clearColor: true, Color.white);
		commands.SetViewProjectionMatrices(view.worldToCameraMatrix, view.projectionMatrix);
		for (int i = 0; i < renderers.Count; i++)
		{
			Renderer renderer = renderers[i];
			if ((bool)renderer && renderer.enabled && !renderer.forceRenderingOff && renderer.gameObject.activeInHierarchy && (view.cullingMask & (1 << renderer.gameObject.layer)) != 0 && renderer.transform.IsChildOf(aircraft))
			{
				for (int j = 0; j < submeshes[i]; j++)
				{
					commands.DrawRenderer(renderer, cutout, j, 0);
				}
			}
		}
		RenderTexture active = RenderTexture.active;
		Graphics.ExecuteCommandBuffer(commands);
		RenderTexture.active = active;
		return true;
	}

	internal void Dispose()
	{
		commands?.Release();
		commands = null;
		if ((bool)Texture)
		{
			Texture.Release();
			Object.Destroy(Texture);
			Texture = null;
		}
		if ((bool)cutout)
		{
			Object.Destroy(cutout);
		}
		renderers.Clear();
		submeshes.Clear();
		owner = null;
	}
}
