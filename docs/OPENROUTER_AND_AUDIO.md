# OpenRouter and audio guide

## Landmark summaries

The app gets landmark names and short English extracts from Wikipedia. When an
arrival is detected, OpenRouter's OpenAI-compatible chat completions endpoint
summarizes that extract into two short spoken-English sentences. The default
model is OpenRouter's `particle-ai/particle-1:free`.
If the request fails or there is no source extract, the app uses the Wikipedia
text directly.

For Unity Editor runs, set `OPENROUTER_API_KEY` in the project-root `.env`.
Optional overrides are `OPENROUTER_MODEL` and `OPENROUTER_BASE_URL`. `.env` is
git-ignored and is read only in the Editor; it is not included in Android builds.

For a local Android development build, provision
`Application.persistentDataPath/glassguide.llm.json` on that device with
`{"key":"...","endpoint":"https://openrouter.ai/api/v1/chat/completions","model":"openrouter/free"}`.
Do not copy the project `.env` into StreamingAssets or commit either secret
file. A production release should call OpenRouter through a server-side proxy
so the API key is not extractable from the app.

## Speech

Both phone and glasses views share the same guide state and Android `TextToSpeech`
queue. Speech is set to `en-US`; the device's installed English TTS voice speaks
the same final summary displayed by the UI. Android routes the navigation speech
audio to the active output. When XREAL One is connected, check its Sound OSD
audio protocol and device volume if the phone reports speech but the glasses are
silent. The Unity Editor only logs narration and cannot verify physical audio.

To verify on hardware, connect the phone or XREAL One, choose **Test voice** in
Settings, then arrive at a landmark and use **Replay**. Confirm that the final
English text is both visible and audible. If English voice data is missing,
install an English voice in Android Text-to-Speech settings.
