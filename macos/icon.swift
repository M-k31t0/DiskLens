import AppKit

// Generate all iconset resolutions from the app's four ring segments.
let directory=URL(fileURLWithPath:CommandLine.arguments[1],isDirectory:true)
for points in [16,32,128,256,512] {
    for scale in [1,2] {
        let pixels=points*scale
        let bitmap=NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:pixels,pixelsHigh:pixels,bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:0,bitsPerPixel:0)!
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current=NSGraphicsContext(bitmapImageRep:bitmap)!
        let transform=NSAffineTransform()
        transform.scale(by:CGFloat(pixels)/1024)
        transform.concat()
        let tile=NSBezierPath(roundedRect:NSRect(x:99,y:99,width:826,height:826),xRadius:195,yRadius:195)
        NSGraphicsContext.saveGraphicsState()
        let shadow=NSShadow()
        shadow.shadowColor=NSColor.black.withAlphaComponent(0.25)
        shadow.shadowBlurRadius=25
        shadow.shadowOffset=NSSize(width:0,height:-14)
        shadow.set()
        NSColor.white.setFill()
        tile.fill()
        NSGraphicsContext.restoreGraphicsState()
        NSGradient(starting:.white,ending:NSColor(white:0.93,alpha:1))!.draw(in:tile,angle:-90)
        var start: CGFloat=90
        for (value,amount) in [(0x2886f7,132),(0x6258db,108),(0xac84e0,56),(0x3ac5b6,64)] {
            let c=NSColor(srgbRed:CGFloat(value>>16)/255,green:CGFloat((value>>8)&255)/255,blue:CGFloat(value&255)/255,alpha:1)
            c.setStroke()
            let arc=NSBezierPath()
            arc.lineWidth=151
            arc.appendArc(withCenter:NSPoint(x:512,y:512),radius:239,startAngle:start-1.2,endAngle:start-CGFloat(amount)+1.2,clockwise:true)
            arc.stroke()
            start-=CGFloat(amount)
        }
        NSGraphicsContext.restoreGraphicsState()
        let suffix=scale==2 ? "@2x" : ""
        try bitmap.representation(using:.png,properties:[:])!.write(to:directory.appendingPathComponent("icon_\(points)x\(points)\(suffix).png"))
    }
}
