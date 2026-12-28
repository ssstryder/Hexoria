import AVFoundation
// music <silent.mp4> <music.wav> <out.mp4>: lays music under a video, repeats it if needed and fades it in and out
let a = CommandLine.arguments
let video = AVURLAsset(url: URL(fileURLWithPath: a[1])), music = AVURLAsset(url: URL(fileURLWithPath: a[2])), out = URL(fileURLWithPath: a[3])
let done = DispatchSemaphore(value: 0)
Task {
  let length = try await video.load(.duration), piece = try await music.load(.duration)
  let sound = AVMutableComposition(), track = sound.addMutableTrack(withMediaType: .audio, preferredTrackID: 1)!
  let source = try await music.loadTracks(withMediaType: .audio)[0]
  var at = CMTime.zero
  while at < length { let part = min(piece, length - at); try track.insertTimeRange(CMTimeRange(start: .zero, duration: part), of: source, at: at); at = at + part }
  let levels = AVMutableAudioMixInputParameters(track: track), fade = CMTime(seconds: 3.4, preferredTimescale: 600)
  levels.setVolumeRamp(fromStartVolume: 0, toEndVolume: 0.9, timeRange: CMTimeRange(start: .zero, duration: CMTime(seconds: 1.5, preferredTimescale: 600)))
  levels.setVolumeRamp(fromStartVolume: 0.9, toEndVolume: 0, timeRange: CMTimeRange(start: length - fade, duration: fade))
  let mix = AVMutableAudioMix(); mix.inputParameters = [levels]
  let m4a = out.deletingPathExtension().appendingPathExtension("m4a")
  let first = AVAssetExportSession(asset: sound, presetName: AVAssetExportPresetAppleM4A)!
  first.audioMix = mix
  try await first.export(to: m4a, as: .m4a)
  let both = AVMutableComposition(), all = CMTimeRange(start: .zero, duration: length)
  try both.addMutableTrack(withMediaType: .video, preferredTrackID: 1)!.insertTimeRange(all, of: try await video.loadTracks(withMediaType: .video)[0], at: .zero)
  try both.addMutableTrack(withMediaType: .audio, preferredTrackID: 2)!.insertTimeRange(all, of: try await AVURLAsset(url: m4a).loadTracks(withMediaType: .audio)[0], at: .zero)
  let second = AVAssetExportSession(asset: both, presetName: AVAssetExportPresetPassthrough)!   // the pictures stay as they are
  second.shouldOptimizeForNetworkUse = true
  try? FileManager.default.removeItem(at: out)
  try await second.export(to: out, as: .mp4)
  try FileManager.default.removeItem(at: m4a)
  print("music added, seconds \(length.seconds)")
  done.signal()
}
done.wait()
