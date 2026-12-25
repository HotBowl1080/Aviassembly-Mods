namespace Aviassembly.Atmosphere;

public sealed class WeatherMenuBlocker : InputBlocker
{
	private void OnEnable()
	{
	}

	private void OnDisable()
	{
		Release();
	}

	private void OnDestroy()
	{
		Release();
	}

	public void Claim()
	{
		if ((bool)Singleton<InputManager>.Instance)
		{
			Singleton<InputManager>.Instance.currentInputBlocker = this;
		}
	}

	public void Release()
	{
		if ((bool)Singleton<InputManager>.Instance && Singleton<InputManager>.Instance.currentInputBlocker == this)
		{
			Singleton<InputManager>.Instance.currentInputBlocker = null;
		}
	}
}
