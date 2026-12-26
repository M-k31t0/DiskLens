import AppKit
import Security
import CryptoKit

private final class Redirects: NSObject, URLSessionTaskDelegate {
    func urlSession(_ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse,
                    newRequest request: URLRequest, completionHandler: @escaping (URLRequest?) -> Void) {
        let hosts=["release-assets.githubusercontent.com","objects.githubusercontent.com","github-releases.githubusercontent.com"]
        if let url=request.url,url.scheme=="https",url.port==nil,let host=url.host,hosts.contains(host),url.user==nil {
            completionHandler(request)
        }else{completionHandler(nil)}
    }
}

@MainActor final class MacUpdates {
    private let site="https://github.com/M-k31t0/DiskLens/releases"
    static let asset="DiskLens-macOS-universal.dmg"
    private let current=Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "0.0.0"
    private let send: (Payload)->Void
    private var timer: Timer?
    private var job: Task<Void,Never>?
    private(set) var applying=false
    private(set) var installing=false
    private var offer: (version:String,digest:String,size:Int)?
    private let session: URLSession
    init(_ send: @escaping (Payload)->Void){
        self.send=send
        let config=URLSessionConfiguration.ephemeral
        config.httpShouldSetCookies=false
        config.urlCredentialStorage=nil
        config.timeoutIntervalForRequest=15
        config.timeoutIntervalForResource=120
        session=URLSession(configuration:config,delegate:Redirects(),delegateQueue:nil)
    }
    func start(){
        check()
        timer=Timer.scheduledTimer(withTimeInterval:21600,repeats:true){[weak self] _ in
            Task { @MainActor in self?.check() }
        }
    }
    func showNotes(){ NSWorkspace.shared.open(URL(string:site+"/latest")!) }
    func showLaunchHelp(){ NSWorkspace.shared.open(URL(string:"https://support.apple.com/ja-jp/102445")!) }
    private func status(_ stage:String,_ message:String="",percent:Int=0){
        send(["type":"update","status":stage,"text":message,"current":current,"installed":true,
              "latest":offer?.version ?? "","bytes":offer?.size ?? 0,"percent":percent])
    }
    private struct Release: Decodable {
        struct Asset: Decodable {
            let name,state,browser_download_url: String
            let digest: String?
            let size: Int
        }
        let tag_name:String
        let draft,prerelease: Bool
        let assets:[Asset]
    }
    nonisolated static func newer(_ tag:String,than current:String)->Bool {
        guard tag.range(of:#"^v(0|[1-9][0-9]{0,2})\.(0|[1-9][0-9]{0,2})\.(0|[1-9][0-9]{0,4})\z"#,options:.regularExpression) != nil else {return false}
        let remote=tag.dropFirst().split(separator:".").compactMap{Int($0)}
        let local=current.split(separator:".").compactMap{Int($0)}
        return remote.count==3 && local.count==3 && local.lexicographicallyPrecedes(remote)
    }
    private func get(_ address:String,size:Int?=nil,progress:Bool=false) async throws -> Data {
        var req=URLRequest(url:URL(string:address)!)
        req.setValue("DiskLens/"+current,forHTTPHeaderField:"User-Agent")
        let (stream,response)=try await session.bytes(for:req)
        guard let http=response as? HTTPURLResponse,http.statusCode==200 else {throw URLError(.badServerResponse)}
        let limit=size ?? 1048576
        guard response.expectedContentLength<=Int64(limit) else {throw URLError(.dataLengthExceedsMaximum)}
        var data=Data()
        data.reserveCapacity(limit)
        for try await byte in stream {
            guard data.count<limit else {throw URLError(.dataLengthExceedsMaximum)}
            data.append(byte)
            if data.count % 32768 == 0 {
                try Task.checkCancellation()
                if progress {status("downloading",percent:data.count*100/limit)}
            }
        }
        guard size==nil || data.count==size else {throw URLError(.badServerResponse)}
        return data
    }
    func check(){
        if job != nil {return}
        offer=nil
        status("checking")
        job=Task {
            defer {job=nil}
            do {
                let data=try await get("https://api.github.com/repos/M-k31t0/DiskLens/releases/latest")
                let release=try JSONDecoder().decode(Release.self,from:data)
                guard !release.draft,!release.prerelease,Self.newer(release.tag_name,than:current) else {status("current");return}
                let address=site+"/download/"+release.tag_name+"/"+Self.asset
                guard let dmg=release.assets.first(where:{$0.name==Self.asset && $0.state=="uploaded"}),
                      dmg.browser_download_url==address,dmg.size>0,dmg.size<=67108864,
                      let digest=dmg.digest,digest.range(of:#"^sha256:[a-f0-9]{64}\z"#,options:.regularExpression) != nil,
                      release.assets.contains(where:{$0.name==Self.asset+".sig" && $0.size==384 && $0.state=="uploaded" && $0.browser_download_url==address+".sig"})
                    else {status("error","Mac 版の配布情報を確認できません。しばらくしてから再確認してください。");return}
                offer=(String(release.tag_name.dropFirst()),String(digest.dropFirst(7)),dmg.size)
                status("available")
            }catch{status("error","GitHub に接続できません。通信環境を確認してください。")}
        }
    }
    static func authentic(version:String,digest:String,signature:Data)->Bool {
        verify(Data("\(asset)\nv\(version)\n\(digest)\n".utf8),signature:signature)
    }
    static func verify(_ payload:Data,signature:Data)->Bool {
        let options: [CFString:Any]=[kSecAttrKeyType:kSecAttrKeyTypeRSA,kSecAttrKeyClass:kSecAttrKeyClassPublic]
        guard let file=Bundle.main.url(forResource:"update-key",withExtension:"der"),
              let der=try? Data(contentsOf:file),
              let key=SecKeyCreateWithData(der as CFData,options as CFDictionary,nil) else {return false}
        return SecKeyVerifySignature(key,.rsaSignatureMessagePKCS1v15SHA256,payload as CFData,signature as CFData,nil)
    }
    func cancel(){if applying && !installing {job?.cancel()}}
    func fetch(_ requested:String?){
        guard let offer=offer,requested==offer.version,job==nil else {return}
        applying=true
        status("downloading")
        job=Task {
            defer {job=nil;applying=false;installing=false}
            do {
                let address=site+"/download/v"+offer.version+"/"+Self.asset
                let signature=try await get(address+".sig",size:384)
                guard Self.authentic(version:offer.version,digest:offer.digest,signature:signature) else {throw URLError(.cannotDecodeContentData)}
                let data=try await get(address,size:offer.size,progress:true)
                try Task.checkCancellation()
                status("downloading",percent:100)
                let hash=SHA256.hash(data:data).map{String(format:"%02x",$0)}.joined()
                guard hash==offer.digest else {throw URLError(.cannotDecodeContentData)}
                installing=true
                status("installing")
                try await MacInstaller.install(data,version:offer.version,current:current,
                                               at:Bundle.main.bundleURL,launch:MacInstaller.relaunch)
                installing=false
                NSApp.terminate(nil)
            }catch is MacInstaller.LaunchPolicyError {
                status("blocked")
            }catch{
                if Task.isCancelled {status("available","ダウンロードを中止しました。")}
                else if installing {
                    status("error",(error as? Failure)?.reason ?? "更新を適用できませんでした。空き容量と書き込み権限を確認してください。")
                }
                else {status("error","ダウンロードまたは検証に失敗したため、更新を中止しました。")}
            }
        }
    }
}
