package com.example.codegen

import com.google.devtools.ksp.processing.CodeGenerator
import com.google.devtools.ksp.processing.Dependencies
import com.google.devtools.ksp.processing.Resolver
import com.google.devtools.ksp.processing.SymbolProcessor
import com.google.devtools.ksp.symbol.KSAnnotated
import com.google.devtools.ksp.symbol.KSClassDeclaration
import com.squareup.kotlinpoet.FileSpec
import com.squareup.kotlinpoet.FunSpec
import com.squareup.kotlinpoet.KModifier
import com.squareup.kotlinpoet.ksp.writeTo

internal class MarkerRegistryProcessor(
    private val codeGenerator: CodeGenerator,
) : SymbolProcessor {
    override fun process(resolver: Resolver): List<KSAnnotated> {
        val symbols = resolver.getSymbolsWithAnnotation("com.example.codegen.GenerateTag")
        symbols.filterIsInstance<KSClassDeclaration>().forEach { decl ->
            val containing = decl.containingFile ?: return@forEach
            val pkg = decl.packageName.asString()
            val className = decl.simpleName.asString()
            val fileSpec = FileSpec.builder(pkg, "${className}Tag")
                .addFunction(
                    FunSpec.builder("tagOf$className")
                        .addModifiers(KModifier.INTERNAL)
                        .returns(String::class)
                        .addStatement("return %S", "$pkg.$className")
                        .build()
                )
                .build()
            fileSpec.writeTo(
                codeGenerator,
                Dependencies(aggregating = false, containing),
            )
        }
        return emptyList()
    }
}
