// Translation services: Google (free), DeepL, DeepSeek, Ollama (local AI) and any OpenAI-compatible AI.
// Pure helpers (request bodies, response parsing, language codes) plus the network calls.
import Foundation

enum TranslationService: String, CaseIterable, Sendable {
    case google, deepl, deepseek, ollama, openai

    static let defaultDeepSeekModel = "deepseek-chat"
    static let defaultOllamaURL = "http://localhost:11434"
    static let defaultAIURL = "https://api.openai.com/v1"
    static let defaultAIModel = "gpt-4o-mini"

    var displayName: String {
        switch self {
        case .google: return L("Google Translate (free)")
        case .deepl: return "DeepL"
        case .deepseek: return "DeepSeek (AI)"
        case .ollama: return L("Ollama (local AI)")
        case .openai: return L("OpenAI-compatible AI")
        }
    }
}

/// What the service needs, copied out of Settings so a request does not depend on the main actor.
struct ServiceConfig: Equatable, Sendable {
    var service: TranslationService
    var deeplKey = ""
    var deepseekKey = ""
    var deepseekModel = TranslationService.defaultDeepSeekModel
    var ollamaURL = TranslationService.defaultOllamaURL
    var ollamaModel = ""
    var aiURL = TranslationService.defaultAIURL
    var aiKey = ""
    var aiModel = TranslationService.defaultAIModel
}

struct ServiceError: Error, Sendable {
    let message: String
    init(_ message: String) { self.message = message }
}

enum TranslationLogic {
    // MARK: Languages

    static func isAuto(_ code: String) -> Bool { code.isEmpty || code.lowercased() == "auto" }

    /// English name of a language code for the AI prompt ("tr" -> "Turkish").
    static func englishName(_ code: String) -> String {
        let c = code.trimmingCharacters(in: .whitespaces)
        switch c.lowercased() {
        case "zh-cn", "zh": return "Chinese (Simplified)"
        case "zh-tw": return "Chinese (Traditional)"
        case "iw": return "Hebrew"
        case "jw": return "Javanese"
        default: break
        }
        if let name = Locale(identifier: "en").localizedString(forIdentifier: c), !name.isEmpty { return name }
        return c
    }

    static func deepLTarget(_ code: String) -> String {
        let c = code.trimmingCharacters(in: .whitespaces).lowercased()
        switch c {
        case "en": return "EN-US"
        case "pt": return "PT-BR"
        case "zh", "zh-cn": return "ZH-HANS"
        case "zh-tw": return "ZH-HANT"
        case "iw": return "HE"
        default: return c.uppercased()
        }
    }

    /// DeepL source codes have no variant; nil lets DeepL detect the language.
    static func deepLSource(_ code: String) -> String? {
        if isAuto(code) { return nil }
        let c = code.trimmingCharacters(in: .whitespaces).lowercased()
        if c == "iw" { return "HE" }
        if let dash = c.firstIndex(of: "-") { return String(c[c.startIndex..<dash]).uppercased() }
        return c.uppercased()
    }

    /// Free DeepL keys end with ":fx" and use their own host.
    static func deepLEndpoint(_ key: String) -> String {
        key.trimmingCharacters(in: .whitespaces).lowercased().hasSuffix(":fx")
            ? "https://api-free.deepl.com/v2/translate"
            : "https://api.deepl.com/v2/translate"
    }

    static func deepLBody(_ text: String, from: String, to: String) -> Data? {
        var o: [String: Any] = ["text": [text], "target_lang": deepLTarget(to)]
        if let src = deepLSource(from) { o["source_lang"] = src }
        return try? JSONSerialization.data(withJSONObject: o)
    }

    static func parseDeepL(_ data: Data) -> String? {
        guard let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let list = root["translations"] as? [[String: Any]] else { return nil }
        let out = list.compactMap { $0["text"] as? String }.joined().trimmingCharacters(in: .whitespacesAndNewlines)
        return out.isEmpty ? nil : out
    }

    // MARK: AI (OpenAI-compatible chat)

    static func systemPrompt(from: String, to: String) -> String {
        let source = isAuto(from) ? "the language it is written in" : englishName(from)
        let target = englishName(to)
        return "You translate video and game subtitles from \(source) into \(target). "
            + "The text was read from the screen with OCR and may contain small recognition errors; fix them silently. "
            + "Keep the meaning, tone and names. Reply with the translation only: no quotes, notes, explanations or alternatives. "
            + "If the text is already in \(target), reply with it unchanged."
    }

    /// Base URL ("http://localhost:11434", ".../v1", ".../v1/") -> ".../v1/chat/completions".
    static func chatEndpoint(_ baseURL: String, addV1: Bool) -> String {
        var b = baseURL.trimmingCharacters(in: .whitespaces)
        while b.hasSuffix("/") { b.removeLast() }
        if b.lowercased().hasSuffix("/chat/completions") { return b }
        if addV1 && !b.lowercased().hasSuffix("/v1") { b += "/v1" }
        return b + "/chat/completions"
    }

    static func chatBody(model: String, from: String, to: String, text: String) -> Data? {
        let o: [String: Any] = [
            "model": model,
            "temperature": 0.2,
            "stream": false,
            "messages": [
                ["role": "system", "content": systemPrompt(from: from, to: to)],
                ["role": "user", "content": text],
            ],
        ]
        return try? JSONSerialization.data(withJSONObject: o)
    }

    static func parseChat(_ data: Data) -> String? {
        guard let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let choices = root["choices"] as? [[String: Any]],
              let message = choices.first?["message"] as? [String: Any],
              let content = message["content"] as? String else { return nil }
        return cleanAIText(content)
    }

    /// Removes reasoning blocks and wrapping quotes some models add.
    static func cleanAIText(_ input: String) -> String? {
        var s = input
        while let open = s.range(of: "<think>", options: .caseInsensitive) {
            if let close = s.range(of: "</think>", options: .caseInsensitive, range: open.upperBound..<s.endIndex) {
                s.removeSubrange(open.lowerBound..<close.upperBound)
            } else {
                s.removeSubrange(open.lowerBound..<s.endIndex)   // unterminated reasoning: drop the rest
            }
        }
        s = s.trimmingCharacters(in: .whitespacesAndNewlines)
        if s.count >= 2 {
            let first = s.first!, last = s.last!
            if (first == "\"" && last == "\"") || (first == "\u{201C}" && last == "\u{201D}") {
                s = String(s.dropFirst().dropLast()).trimmingCharacters(in: .whitespacesAndNewlines)
            }
        }
        return s.isEmpty ? nil : s
    }

    /// Names of the models installed in Ollama (GET /api/tags).
    static func parseOllamaModels(_ data: Data) -> [String] {
        guard let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let models = root["models"] as? [[String: Any]] else { return [] }
        return models.compactMap { $0["name"] as? String }.filter { !$0.isEmpty }
    }

    /// Short reason from an error body ({"error":{"message":..}} / {"message":..} / {"error":".."}).
    static func errorMessage(_ data: Data) -> String {
        if let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any] {
            if let e = root["error"] as? String { return e }
            if let e = root["error"] as? [String: Any], let m = e["message"] as? String { return m }
            if let m = root["message"] as? String { return m }
        }
        let text = String(decoding: data, as: UTF8.self)
        return text.count > 160 ? String(text.prefix(160)) : text
    }

    // MARK: Network

    static func session(timeout: TimeInterval) -> URLSession {
        let c = URLSessionConfiguration.ephemeral
        c.timeoutIntervalForRequest = timeout
        c.timeoutIntervalForResource = timeout
        return URLSession(configuration: c)
    }

    /// Translates with DeepL, DeepSeek, Ollama or an OpenAI-compatible server. Throws ServiceError with a
    /// message that can be shown to the user.
    static func translate(_ text: String, from: String, to: String, config: ServiceConfig) async throws -> String {
        switch config.service {
        case .google: throw ServiceError("Google is handled by the translator")
        case .deepl: return try await deepL(text, from: from, to: to, key: config.deeplKey)
        case .deepseek:
            return try await chat(text, from: from, to: to, baseURL: "https://api.deepseek.com", addV1: false,
                                  key: config.deepseekKey, model: config.deepseekModel, name: "DeepSeek")
        case .ollama:
            return try await chat(text, from: from, to: to, baseURL: config.ollamaURL, addV1: true,
                                  key: "", model: config.ollamaModel, name: "Ollama")
        case .openai:
            return try await chat(text, from: from, to: to, baseURL: config.aiURL, addV1: false,
                                  key: config.aiKey, model: config.aiModel, name: "AI")
        }
    }

    private static func deepL(_ text: String, from: String, to: String, key rawKey: String) async throws -> String {
        let key = rawKey.trimmingCharacters(in: .whitespaces)
        if key.isEmpty { throw ServiceError(L("Enter your DeepL API key.")) }
        guard let url = URL(string: deepLEndpoint(key)), let body = deepLBody(text, from: from, to: to) else {
            throw ServiceError("DeepL: bad request")
        }
        var request = URLRequest(url: url, timeoutInterval: 6)
        request.httpMethod = "POST"
        request.httpBody = body
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue("DeepL-Auth-Key \(key)", forHTTPHeaderField: "Authorization")
        let (data, status) = try await send(request, timeout: 6)
        if !(200..<300).contains(status) {
            switch status {
            case 401, 403: throw ServiceError(L("DeepL rejected the API key."))
            case 456: throw ServiceError(L("The DeepL character quota is used up for this month."))
            default: throw ServiceError("DeepL: HTTP \(status) \(errorMessage(data))")
            }
        }
        guard let result = parseDeepL(data) else { throw ServiceError(L("DeepL sent an empty answer.")) }
        return result
    }

    private static func chat(_ text: String, from: String, to: String, baseURL: String, addV1: Bool,
                             key rawKey: String, model rawModel: String, name: String) async throws -> String {
        let key = rawKey.trimmingCharacters(in: .whitespaces)
        let model = rawModel.trimmingCharacters(in: .whitespaces)
        if name != "Ollama" && key.isEmpty { throw ServiceError(L("Enter your %@ API key.", name)) }
        if model.isEmpty { throw ServiceError(L("Choose a %@ model.", name)) }
        guard let url = URL(string: chatEndpoint(baseURL, addV1: addV1)),
              let body = chatBody(model: model, from: from, to: to, text: text) else {
            throw ServiceError("\(name): bad server address")
        }
        var request = URLRequest(url: url, timeoutInterval: 60)
        request.httpMethod = "POST"
        request.httpBody = body
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        if !key.isEmpty { request.setValue("Bearer \(key)", forHTTPHeaderField: "Authorization") }
        let data: Data, status: Int
        do {
            (data, status) = try await send(request, timeout: 60)
        } catch let e as URLError where name == "Ollama" && e.code != .timedOut && e.code != .cancelled {
            throw ServiceError(L("Ollama is not running. Start Ollama and try again."))
        }
        if !(200..<300).contains(status) {
            switch status {
            case 401, 403: throw ServiceError(L("%@ rejected the API key.", name))
            case 402: throw ServiceError(L("%@: the account has no balance left.", name))
            case 404 where name == "Ollama": throw ServiceError(L("Ollama has no model named \"%@\". Install it with: ollama pull %@", model, model))
            case 429: throw ServiceError(L("%@: too many requests, slow down or check your plan.", name))
            default: throw ServiceError("\(name): HTTP \(status) \(errorMessage(data))")
            }
        }
        guard let result = parseChat(data) else { throw ServiceError(L("%@ sent an empty answer.", name)) }
        return result
    }

    private static func send(_ request: URLRequest, timeout: TimeInterval) async throws -> (Data, Int) {
        do {
            let (data, response) = try await session(timeout: timeout).data(for: request)
            return (data, (response as? HTTPURLResponse)?.statusCode ?? 0)
        } catch let e as URLError where e.code == .timedOut {
            throw ServiceError(L("The translation service did not answer in time."))
        }
    }

    /// Models installed in Ollama, for the model list in the window. Empty when Ollama is not running.
    static func ollamaModels(baseURL: String) async -> [String] {
        var b = baseURL.trimmingCharacters(in: .whitespaces)
        while b.hasSuffix("/") { b.removeLast() }
        guard let url = URL(string: b + "/api/tags") else { return [] }
        let request = URLRequest(url: url, timeoutInterval: 6)
        guard let (data, response) = try? await session(timeout: 6).data(for: request),
              (response as? HTTPURLResponse)?.statusCode == 200 else { return [] }
        return parseOllamaModels(data)
    }
}
