namespace PSharp8.Audio;
  
public class Soundtrack(string name, List<Track> tracks)
{
    internal string Name => name;
    internal List<Track> Tracks => tracks;
}

public class Track(List<TrackPart> parts, int channel)
{
    internal List<TrackPart> Parts => parts;
    internal int Channel => channel;
}

public class TrackPart(string filename, bool loop)
{
    internal string Filename => filename;
    internal bool Loop => loop;
}