using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Aviassembly.Atmosphere;

public sealed class InstrumentArtwork : IDisposable
{
	public const string ResourcePrefix = "Aviassembly.Atmosphere.InstrumentUI.";

	private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

	private readonly List<Texture2D> textures = new List<Texture2D>();

	public Sprite Load(string asset, Vector2Int sourceSize, Vector4 border = default(Vector4))
	{
		Vector4 vector = border;
		string key = asset + ":" + vector.ToString();
		if (sprites.TryGetValue(key, out var value))
		{
			return value;
		}
		byte[] data;
		using (Stream stream = typeof(InstrumentArtwork).Assembly.GetManifestResourceStream("Aviassembly.Atmosphere.InstrumentUI." + asset + ".png"))
		{
			if (stream == null)
			{
				throw new InvalidOperationException("Missing instrument artwork: " + asset);
			}
			using MemoryStream memoryStream = new MemoryStream();
			stream.CopyTo(memoryStream);
			data = memoryStream.ToArray();
		}
		Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false, linear: false);
		try
		{
			if (!texture2D.LoadImage(data, markNonReadable: true) || texture2D.width != sourceSize.x || texture2D.height != sourceSize.y)
			{
				throw new InvalidOperationException("Instrument artwork dimensions differ from manifest: " + asset);
			}
			texture2D.name = asset;
			texture2D.wrapMode = TextureWrapMode.Clamp;
			texture2D.filterMode = FilterMode.Bilinear;
			texture2D.anisoLevel = 0;
			Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
			sprite.name = asset;
			sprites.Add(key, sprite);
			textures.Add(texture2D);
			return sprite;
		}
		catch
		{
			UnityEngine.Object.Destroy(texture2D);
			throw;
		}
	}

	public Image Image(Transform parent, string name, string asset, Vector2Int sourceSize, Vector2 displaySize, Vector4 border = default(Vector4))
	{
		Image image = Rect(parent, name, displaySize).gameObject.AddComponent<Image>();
		image.sprite = Load(asset, sourceSize, border);
		image.type = ((!(border == Vector4.zero)) ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple);
		image.raycastTarget = false;
		return image;
	}

	public static RectTransform Rect(Transform parent, string name, Vector2 size)
	{
		RectTransform rectTransform = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
		rectTransform.SetParent(parent, worldPositionStays: false);
		Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
		Vector2 anchorMin = (rectTransform.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		rectTransform.sizeDelta = size;
		return rectTransform;
	}

	public void Dispose()
	{
		foreach (Sprite value in sprites.Values)
		{
			if ((bool)value)
			{
				UnityEngine.Object.Destroy(value);
			}
		}
		foreach (Texture2D texture in textures)
		{
			if ((bool)texture)
			{
				UnityEngine.Object.Destroy(texture);
			}
		}
		sprites.Clear();
		textures.Clear();
	}
}
