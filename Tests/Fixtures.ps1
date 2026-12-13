$ErrorActionPreference='Stop'
$null=New-Item -ItemType Directory -Force artifacts/fixtures
function New-Tone([string]$file,[string]$encoder){
 & ffmpeg -v error -f lavfi -i sine=frequency=400:duration=10 -c:a $encoder -y "artifacts/fixtures/$file"
 if($LASTEXITCODE){throw "Fixture generation failed for $file"}
}
New-Tone 'tone.flac' 'flac'
New-Tone 'pcm16.wav' 'pcm_s16le'
New-Tone 'pcm24.wav' 'pcm_s24le'
New-Tone 'tone.mp3' 'libmp3lame'
New-Tone 'tone.ogg' 'libvorbis'
New-Tone 'tone.opus' 'libopus'
New-Tone 'tone.m4a' 'aac'
New-Tone 'tone.aac' 'aac'
New-Tone 'lossless.m4a' 'alac'
foreach($file in 'motion.mp4','motion.mkv','motion.webm'){
 $video='libx264'
 $audio='aac'
 if($file.EndsWith('webm')){$video='libvpx-vp9';$audio='libopus'}
 & ffmpeg -v error -f lavfi -i testsrc2=size=320x240:rate=24:duration=6 -f lavfi -i sine=frequency=480:duration=6 -c:v $video -c:a $audio -y "artifacts/fixtures/$file"
 if($LASTEXITCODE){throw "Fixture generation failed for $file"}
}
