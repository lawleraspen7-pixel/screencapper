param(
    [Parameter(Mandatory = $true)]
    [string]$PngPath,

    [Parameter(Mandatory = $true)]
    [string]$IcoPath
)

$pngBytes = [System.IO.File]::ReadAllBytes($PngPath)
$width = 0
$height = 0
$colorCount = 0
$reserved = 0
$planes = 1
$bitCount = 32
$bytesInRes = $pngBytes.Length
$imageOffset = 22

$stream = [System.IO.File]::Create($IcoPath)
try {
    $writer = New-Object System.IO.BinaryWriter($stream)
    $writer.Write([UInt16]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]1)
    $writer.Write([byte]$width)
    $writer.Write([byte]$height)
    $writer.Write([byte]$colorCount)
    $writer.Write([byte]$reserved)
    $writer.Write([UInt16]$planes)
    $writer.Write([UInt16]$bitCount)
    $writer.Write([UInt32]$bytesInRes)
    $writer.Write([UInt32]$imageOffset)
    $writer.Write($pngBytes)
    $writer.Flush()
}
finally {
    $stream.Dispose()
}
