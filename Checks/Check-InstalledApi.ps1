param([string]$GamePath = 'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag')
$ErrorActionPreference = 'Stop'
# Load from bytes: a downloaded BepInEx install keeps Zone.Identifier streams that block Add-Type.
$null = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes((Join-Path $GamePath 'BepInEx\core\Mono.Cecil.dll')))
$managed = Join-Path $GamePath 'Gorilla Tag_Data\Managed'
$game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed 'Assembly-CSharp.dll'))
$urp = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed 'Unity.RenderPipelines.Universal.Runtime.dll'))
$core = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed 'Unity.RenderPipelines.Core.Runtime.dll'))
$script:checks = 0
function Assert-Shape([bool]$Condition, [string]$Name) {
    if (-not $Condition) { throw "Installed API changed: $Name" }
    $script:checks++
}
try {
    $tagger = $game.MainModule.Types | Where-Object FullName -EQ 'GorillaTagger'
    $particle = $tagger.Methods | Where-Object Name -EQ 'ShowCosmeticParticles'
    Assert-Shape ($particle.Parameters.Count -eq 1 -and $particle.Parameters[0].ParameterType.FullName -eq 'System.Boolean' -and $particle.ReturnType.FullName -eq 'System.Void') 'native cosmetic particle method'
    $thirdPerson = $tagger.Fields | Where-Object Name -EQ 'thirdPersonCamera'
    Assert-Shape ($thirdPerson.IsPublic -and $thirdPerson.FieldType.FullName -eq 'UnityEngine.GameObject') 'desktop shoulder camera field'
    $hasInstance = $tagger.Fields | Where-Object Name -EQ 'hasInstance'
    Assert-Shape ($hasInstance.IsStatic -and $hasInstance.IsPublic) 'GorillaTagger.hasInstance'
    $awake = $tagger.Methods | Where-Object Name -EQ 'Awake'
    $activation = @($awake.Body.Instructions | Where-Object { "$($_.Operand)" -match 'GorillaTagger::thirdPersonCamera' })
    Assert-Shape ($activation.Count -gt 0) 'shoulder camera activated by GorillaTagger.Awake'
    $layer = $game.MainModule.Types | Where-Object FullName -EQ 'UnityLayer'
    $particleLayer = $layer.Fields | Where-Object Name -EQ 'GorillaCosmeticParticle'
    Assert-Shape ($particleLayer.HasConstant -and $particleLayer.Constant -eq 25) 'native cosmetic particle layer'
    $station = $game.MainModule.Types | Where-Object FullName -EQ 'TeleportStation'
    foreach ($name in @('sourceFriendColliderRef', 'destinationFriendColliderRef', 'destinationJoinTriggerRef')) {
        $field = $station.Fields | Where-Object Name -EQ $name
        Assert-Shape ($field.FieldType.FullName -eq 'XSceneRef') $name
    }
    foreach ($name in @('sourceFriendCollider', 'destinationFriendCollider')) {
        $field = $station.Fields | Where-Object Name -EQ $name
        Assert-Shape ($field.FieldType.FullName -eq 'GorillaFriendCollider') $name
    }
    $joinField = $station.Fields | Where-Object Name -EQ 'destinationJoinTrigger'
    Assert-Shape ($joinField.FieldType.FullName -eq 'GorillaNetworking.GorillaNetworkJoinTrigger') 'destination join field'
    foreach ($name in @('Attempt1PTeleport', 'Attempt3PTeleport')) {
        $method = $station.Methods | Where-Object Name -EQ $name
        Assert-Shape ($method.Parameters.Count -eq 1 -and $method.Parameters[0].ParameterType.FullName -eq 'PhotonMessageInfoWrapped') $name
    }
    $asset = $urp.MainModule.Types | Where-Object FullName -EQ 'UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset'
    foreach ($name in @('renderScale', 'msaaSampleCount', 'shadowDistance', 'shadowCascadeCount', 'mainLightShadowmapResolution', 'additionalLightsShadowmapResolution', 'maxAdditionalLightsCount')) {
        $property = $asset.Properties | Where-Object Name -EQ $name
        Assert-Shape ($property.GetMethod.IsPublic -and $property.SetMethod.IsPublic) "URP $name"
    }
    $cameraData = $urp.MainModule.Types | Where-Object FullName -EQ 'UnityEngine.Rendering.Universal.UniversalAdditionalCameraData'
    foreach ($name in @('renderShadows', 'renderPostProcessing', 'antialiasing')) {
        $property = $cameraData.Properties | Where-Object Name -EQ $name
        Assert-Shape ($property.GetMethod.IsPublic -and $property.SetMethod.IsPublic) "URP camera $name"
    }
    $pipeline = $urp.MainModule.Types | Where-Object FullName -EQ 'UnityEngine.Rendering.Universal.UniversalRenderPipeline'
    $cameraData = $pipeline.Methods | Where-Object Name -EQ 'InitializeStackedCameraData'
    $scaleCall = @($cameraData.Body.Instructions | Where-Object { "$($_.Operand)" -match 'XRSystem::SetRenderScale' })
    Assert-Shape ($scaleCall.Count -gt 0) 'URP camera scale forwards to XRSystem'
    $xr = $core.MainModule.Types | Where-Object FullName -EQ 'UnityEngine.Experimental.Rendering.XRSystem'
    $scaleMethod = $xr.Methods | Where-Object Name -EQ 'SetRenderScale'
    $displayCall = @($scaleMethod.Body.Instructions | Where-Object { "$($_.Operand)" -match 'XRDisplaySubsystem::set_scaleOfAllRenderTargets' })
    Assert-Shape ($displayCall.Count -gt 0) 'XRSystem forwards to display render-target scaling'
    $lck = $game.MainModule.Types | Where-Object FullName -EQ 'LckWallCameraSpawner'
    $prewarm = $lck.Methods | Where-Object Name -EQ 'CreatePrewarmCamera'
    $stereoCalls = @($prewarm.Body.Instructions | Where-Object { "$($_.Operand)" -match 'Camera::set_stereoTargetEye' })
    Assert-Shape ($stereoCalls.Count -eq 1) 'LCK guarded setter call'
    Write-Output "Passed $script:checks installed-assembly API/IL checks. No Unity native or game method was executed."
}
finally {
    $game.Dispose()
    $urp.Dispose()
    $core.Dispose()
}
