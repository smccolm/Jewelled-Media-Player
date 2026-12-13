param([string]$Reference)
$ErrorActionPreference='Stop'
$folder='artifacts/preview'
$render="$folder/mode-3.png"
# Use a light test background so edge defects are visible in dark viewers.
& magick -size 1327x1184 pattern:checkerboard $render -compose over -composite "$folder/transparent-edges.png"
if($LASTEXITCODE){throw 'Edge comparison failed'}
if($Reference){
 if(!(Test-Path -LiteralPath $Reference -PathType Leaf)){throw "Design reference missing at $Reference"}
 & magick $Reference $render +append -resize 1650x "$folder/comparison.png"
 if($LASTEXITCODE){throw 'Visual comparison failed'}
 & magick $Reference $render -compose difference -composite "$folder/difference.png"
 if($LASTEXITCODE){throw 'Difference failed'}
}else{Write-Output 'No reference supplied. Skipping design comparison.'}
foreach($part in @{name="play";geometry="132x136+752+28"},@{name="timer";geometry="254x74+1054+53"},@{name="active";geometry="628x84+669+445"},@{name="seam";geometry="104x248+610+147"}){
 & magick $render -crop $part.geometry +repage "$folder/$($part.name).png"
 if($LASTEXITCODE){throw 'Detail capture failed'}
}
