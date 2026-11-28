import Foundation
import AVFoundation
import Carbon.HIToolbox

enum CatSoundEffect {
    case keyTap
    case keySpace
    case mouseClick
    case mouseScroll
    case purr
    case happyChirp
    case boopSqueak
    case highFive
    case shiftDay
    case shiftNight
    case restChime
}

final class SoundEngine {
    private let sampleRate: Double = 44100.0
    private let engine = AVAudioEngine()
    private var players: [AVAudioPlayerNode] = []
    private var playerCursor = 0
    private let audioQueue = DispatchQueue(label: "com.catkeyboard.sound")
    private var isEngineStarted = false

    private var keySources: [SoundProfileKind: (tap: AVAudioPCMBuffer, wide: AVAudioPCMBuffer)] = [:]
    private var keyBuffers: [Int: AVAudioPCMBuffer] = [:]
    private var strikeLevels = Array(-3...3)
    private var strikeIndex = 7
    private var meowBuffers: [CatVariant: AVAudioPCMBuffer] = [:]
    private var fxBuffers: [CatSoundEffect: AVAudioPCMBuffer] = [:]

    var enabled: Bool = true
    var volume: Float = 0.55
    var soundProfile: SoundProfileKind = .thock

    private let format: AVAudioFormat

    init(preparePlayback: Bool = true) {
        self.format = AVAudioFormat(standardFormatWithSampleRate: sampleRate, channels: 1)!
        if preparePlayback { setupEngine() }
        prebuildBuffers()
    }

    private func setupEngine() {
        for _ in 0..<8 {
            let node = AVAudioPlayerNode()
            engine.attach(node)
            engine.connect(node, to: engine.mainMixerNode, format: format)
            players.append(node)
        }
        startEngineIfNeeded()
    }

    private func startEngineIfNeeded() {
        guard !isEngineStarted else { return }
        do {
            try engine.start()
            isEngineStarted = true
        } catch {
            isEngineStarted = false
        }
    }

    private func prebuildBuffers() {
        for profile in SoundProfileKind.allCases {
            keySources[profile] = (synthesizeKey(profile: profile, isSpace: false, pitchScale: 1.0),
                                   synthesizeKey(profile: profile, isSpace: true, pitchScale: 0.85))
        }

        let meowPitches: [CatVariant: Double] = [
            .white: 1.08, .black: 0.88, .orange: 0.96, .tuxedo: 1.02, .calico: 1.14
        ]
        for breed in CatVariant.allCases {
            meowBuffers[breed] = synthesizeMeow(pitchScale: meowPitches[breed] ?? 1.0)
        }

        fxBuffers[.mouseClick] = synthesizeClick(freq: 1550, dur: 0.032, amp: 0.42)
        fxBuffers[.mouseScroll] = synthesizeClick(freq: 920, dur: 0.022, amp: 0.25)
        fxBuffers[.purr] = synthesizePurr()
        fxBuffers[.happyChirp] = synthesizeChirp()
        fxBuffers[.boopSqueak] = synthesizeToneSweep(f0: 760, f1: 1180, dur: 0.11, amp: 0.36)
        fxBuffers[.highFive] = synthesizeToneSweep(f0: 520, f1: 980, dur: 0.14, amp: 0.42)
        fxBuffers[.shiftDay] = synthesizeChord(freqs: [523.25, 659.25, 783.99], dur: 0.38, amp: 0.34)
        fxBuffers[.shiftNight] = synthesizeChord(freqs: [440.0, 554.37, 659.25], dur: 0.44, amp: 0.32)
        fxBuffers[.restChime] = synthesizeRestChime()
    }

    func playKey(isSpace: Bool) {
        playKey(code: isSpace ? kVK_Space : kVK_ANSI_A)
    }

    func playKey(code: Int, profile: SoundProfileKind? = nil) {
        guard enabled, let buffer = keyBuffer(for: code, profile: profile ?? soundProfile) else { return }
        playBuffer(buffer, gain: volume * 0.70 * nextStrikeGain())
    }

    func keyBuffer(for code: Int, profile: SoundProfileKind) -> AVAudioPCMBuffer? {
        let key = code & 255
        let cacheKey = profile.rawValue * 256 + key
        if let buffer = keyBuffers[cacheKey] { return buffer }
        guard let pair = keySources[profile] else { return nil }
        var source = pair.tap
        var pitch: Double
        var brightness: Double
        switch key {
        case kVK_ANSI_A: (pitch, brightness) = (0.976, 0.08)
        case kVK_ANSI_S: (pitch, brightness) = (1.012, 0.06)
        case kVK_ANSI_D: (pitch, brightness) = (1.032, 0.02)
        case kVK_ANSI_F: (pitch, brightness) = (0.991, 0.09)
        case kVK_Space:
            source = pair.wide
            (pitch, brightness) = (0.930, -0.06)
        case kVK_Return:
            source = pair.wide
            (pitch, brightness) = (1.195, 0.18)
        case kVK_ANSI_KeypadEnter:
            source = pair.wide
            (pitch, brightness) = (1.25, 0.24)
        case kVK_Delete: (pitch, brightness) = (0.993, 0.16)
        default:
            pitch = 0.90 + Double(key * 37 % 101) * 0.0022
            brightness = -0.30 + Double(key * 53 % 97) * 0.007
        }
        let count = Int(Double(source.frameLength - 1) / pitch) + 1
        guard let buf = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: AVAudioFrameCount(count)),
              let dest = buf.floatChannelData?[0], let samples = source.floatChannelData?[0] else { return nil }
        buf.frameLength = AVAudioFrameCount(count)
        var low = 0.0
        let damping = key == kVK_Delete ? exp(-14.0 / sampleRate) : 1.0
        var envelope = 1.0
        for i in 0..<(count - 1) {
            let pos = Double(i) * pitch
            let j = Int(pos)
            let sample = Double(samples[j]) + Double(samples[j + 1] - samples[j]) * (pos - Double(j))
            low += 0.13 * (sample - low)
            dest[i] = Float((sample + brightness * (sample - low)) * envelope)
            envelope *= damping
        }
        dest[count - 1] = 0
        keyBuffers[cacheKey] = buf
        return buf
    }

    func nextStrikeGain() -> Float {
        if strikeIndex == strikeLevels.count {
            let last = strikeLevels[strikeIndex - 1]
            strikeLevels.shuffle()
            if strikeLevels[0] == last { strikeLevels.swapAt(0, 1) }
            strikeIndex = 0
        }
        let gain = pow(10.0, Double(strikeLevels[strikeIndex]) / 20.0)
        strikeIndex += 1
        return Float(gain)
    }

    func playMeow(_ variant: CatVariant) {
        guard enabled, let buf = meowBuffers[variant] else { return }
        playBuffer(buf, gain: volume)
    }

    func play(_ effect: CatSoundEffect) {
        guard enabled else { return }
        if effect == .keyTap { playKey(isSpace: false); return }
        if effect == .keySpace { playKey(isSpace: true); return }
        guard let buf = fxBuffers[effect] else { return }
        playBuffer(buf, gain: volume)
    }

    private func playBuffer(_ buffer: AVAudioPCMBuffer, gain: Float) {
        audioQueue.async { [weak self] in
            guard let self = self else { return }
            self.startEngineIfNeeded()
            guard self.isEngineStarted, !self.players.isEmpty else { return }
            let node = self.players[self.playerCursor % self.players.count]
            self.playerCursor += 1
            node.volume = max(0, min(1.0, gain))
            node.stop()
            node.scheduleBuffer(buffer, at: nil, options: [], completionHandler: nil)
            node.play()
        }
    }

    private func makeBuffer(duration: Double, generator: (Double, Double) -> Double) -> AVAudioPCMBuffer {
        let count = max(1, Int(sampleRate * duration))
        let buf = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: AVAudioFrameCount(count))!
        buf.frameLength = AVAudioFrameCount(count)
        guard let data = buf.floatChannelData?[0] else { return buf }
        for i in 0..<count {
            let t = Double(i) / sampleRate
            let sample = max(-0.98, min(0.98, generator(t, duration)))
            data[i] = Float(sample)
        }
        return buf
    }

    private func synthesizeKey(profile: SoundProfileKind, isSpace: Bool, pitchScale: Double) -> AVAudioPCMBuffer {
        let dur: Double = isSpace ? 0.085 : 0.062
        var seed: UInt64 = UInt64(profile.rawValue * 1337 + (isSpace ? 91 : 17))
        func nextNoise() -> Double {
            seed = seed &* 6364136223846793005 &+ 1442695040888963407
            return Double(Int64(bitPattern: seed) >> 33) / Double(Int32.max)
        }

        switch profile {
        case .thock:
            let base = (isSpace ? 155.0 : 210.0) * pitchScale
            return makeBuffer(duration: dur) { t, _ in
                let env = exp(-t * 52.0)
                let clickEnv = exp(-t * 210.0)
                let body = sin(2.0 * .pi * (base * (1.0 + 0.5 * exp(-t * 95.0))) * t)
                let over = sin(2.0 * .pi * base * 2.15 * t) * 0.25
                return (body * 0.65 + over + nextNoise() * 0.30 * clickEnv) * env * 0.58
            }
        case .clicky:
            let fClick = 2900.0 * pitchScale
            return makeBuffer(duration: 0.055) { t, _ in
                let env1 = exp(-t * 155.0)
                let env2 = t > 0.008 ? exp(-(t - 0.008) * 95.0) : 0.0
                let snap = sin(2.0 * .pi * fClick * t) * env1
                let body = sin(2.0 * .pi * (420.0 * pitchScale) * t) * env2 * 0.5
                return (snap * 0.6 + body + nextNoise() * 0.35 * env1) * 0.52
            }
        case .tactile:
            let f1 = 310.0 * pitchScale
            let f2 = 640.0 * pitchScale
            return makeBuffer(duration: dur) { t, _ in
                let bump = exp(-pow((t - 0.004) / 0.0045, 2.0))
                let tail = exp(-t * 68.0)
                return (sin(2.0 * .pi * f1 * t) * tail * 0.55 + sin(2.0 * .pi * f2 * t) * bump * 0.45 + nextNoise() * 0.18 * bump) * 0.54
            }
        case .silent:
            let f = 140.0 * pitchScale
            return makeBuffer(duration: 0.048) { t, _ in
                let env = exp(-t * 78.0) * min(1.0, t / 0.004)
                return (sin(2.0 * .pi * f * t) * 0.55 + nextNoise() * 0.08) * env * 0.32
            }
        case .pawSoft:
            let f = (isSpace ? 120.0 : 168.0) * pitchScale
            return makeBuffer(duration: 0.072) { t, _ in
                let attack = min(1.0, t / 0.006)
                let env = attack * exp(-t * 42.0)
                let thump = sin(2.0 * .pi * (f * exp(-t * 14.0)) * t)
                let soft = sin(2.0 * .pi * (f * 1.5) * t) * 0.22
                return (thump * 0.72 + soft) * env * 0.52
            }
        }
    }

    private func synthesizeClick(freq: Double, dur: Double, amp: Double) -> AVAudioPCMBuffer {
        makeBuffer(duration: dur) { t, _ in
            let env = exp(-t * 160.0)
            return sin(2.0 * .pi * freq * t) * env * amp
        }
    }

    private func synthesizeMeow(pitchScale: Double) -> AVAudioPCMBuffer {
        var phase = 0.0
        return makeBuffer(duration: 0.34) { t, dur in
            let u = t / dur
            let env = sin(.pi * pow(u, 0.75)) * exp(-u * 0.9)
            let pitchCurve = 540.0 + 260.0 * sin(.pi * min(1.0, u * 1.25)) - 130.0 * u
            let f = pitchCurve * pitchScale
            phase += 2.0 * .pi * f / self.sampleRate
            let s = sin(phase) * 0.65 + sin(phase * 2.0) * 0.25 + sin(phase * 3.0) * 0.10
            return s * env * 0.38
        }
    }

    private func synthesizePurr() -> AVAudioPCMBuffer {
        makeBuffer(duration: 0.36) { t, dur in
            let u = t / dur
            let env = sin(.pi * u)
            let mod = 0.55 + 0.45 * sin(2.0 * .pi * 26.0 * t)
            let carrier = sin(2.0 * .pi * 84.0 * t) * 0.7 + sin(2.0 * .pi * 168.0 * t) * 0.3
            return carrier * mod * env * 0.26
        }
    }

    private func synthesizeChirp() -> AVAudioPCMBuffer {
        var phase = 0.0
        return makeBuffer(duration: 0.18) { t, dur in
            let u = t / dur
            let f = 680.0 + 460.0 * sin(.pi * u)
            phase += 2.0 * .pi * f / self.sampleRate
            let env = sin(.pi * u) * exp(-u * 1.1)
            return (sin(phase) * 0.75 + sin(phase * 2.0) * 0.25) * env * 0.34
        }
    }

    private func synthesizeToneSweep(f0: Double, f1: Double, dur: Double, amp: Double) -> AVAudioPCMBuffer {
        var phase = 0.0
        return makeBuffer(duration: dur) { t, total in
            let u = t / total
            let f = f0 + (f1 - f0) * u
            phase += 2.0 * .pi * f / self.sampleRate
            return sin(phase) * sin(.pi * u) * amp
        }
    }

    private func synthesizeChord(freqs: [Double], dur: Double, amp: Double) -> AVAudioPCMBuffer {
        makeBuffer(duration: dur) { t, total in
            let u = t / total
            let env = min(1.0, t / 0.015) * exp(-u * 3.2)
            var sum = 0.0
            for (idx, f) in freqs.enumerated() {
                let delay = Double(idx) * 0.045
                if t >= delay {
                    sum += sin(2.0 * .pi * f * (t - delay)) / Double(freqs.count)
                }
            }
            return sum * env * amp
        }
    }

    private func synthesizeRestChime() -> AVAudioPCMBuffer {
        let notes: [(Double, Double)] = [(587.33, 0.0), (783.99, 0.12), (1046.50, 0.24)]
        return makeBuffer(duration: 0.65) { t, _ in
            var sum = 0.0
            for (f, start) in notes {
                if t >= start {
                    let dt = t - start
                    let env = min(1.0, dt / 0.01) * exp(-dt * 5.2)
                    sum += (sin(2.0 * .pi * f * dt) * 0.8 + sin(2.0 * .pi * f * 2.0 * dt) * 0.2) * env
                }
            }
            return sum * 0.28
        }
    }
}
