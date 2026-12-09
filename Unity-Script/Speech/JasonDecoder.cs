using System;
using Newtonsoft.Json;
using UnityEngine;

public static class JasonDecoder
{
    public static JsonReturn DecodeJason(string jason)
    {
        return JsonConvert.DeserializeObject<JsonReturn>(jason);
    }
}

[Serializable]
public class JsonReturn
{
    public PhraseFacsPair[] PhraseFacsPairs;

    public JsonReturn(PhraseFacsPair[] sentences)
    {
        PhraseFacsPairs = sentences;
    }
}

[Serializable]

public class PhraseFacsPair
{
    public string Phrase;
    public string[] FacsCodes;

    public PhraseFacsPair(string phrase, string facsCode)
    {
        Phrase = phrase;
        FacsCodes = new[] {facsCode};
    }
    [JsonConstructor]
    public PhraseFacsPair(string phrase, string[] facsCodes)
    {
        Phrase = phrase;
        FacsCodes = facsCodes;
    }
}