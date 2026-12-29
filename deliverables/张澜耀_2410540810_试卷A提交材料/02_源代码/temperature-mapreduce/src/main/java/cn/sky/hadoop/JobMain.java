package cn.sky.hadoop;

import org.apache.hadoop.conf.Configuration;
import org.apache.hadoop.conf.Configured;
import org.apache.hadoop.fs.Path;
import org.apache.hadoop.io.LongWritable;
import org.apache.hadoop.io.Text;
import org.apache.hadoop.mapreduce.Job;
import org.apache.hadoop.mapreduce.lib.input.TextInputFormat;
import org.apache.hadoop.mapreduce.lib.output.TextOutputFormat;
import org.apache.hadoop.util.Tool;
import org.apache.hadoop.util.ToolRunner;

/**
 * Job entry point.
 *
 * Cluster exam command (no arguments):
 *   hadoop jar temperature.jar cn.sky.hadoop.JobMain
 *   input  = hdfs://master:8020/usr/hadoop/in
 *   output = hdfs://master:8020/usr/hadoop/temperature
 *
 * For a local-mode smoke test two explicit paths may be supplied after -D options.
 */
public class JobMain extends Configured implements Tool {
    @Override
    public int run(String[] strings) throws Exception {
        Job job = Job.getInstance(super.getConf(), "mapreduce_temperature");
        job.setJarByClass(JobMain.class);

        Path inputPath = new Path("hdfs://master:8020/usr/hadoop/in");
        Path outputPath = new Path("hdfs://master:8020/usr/hadoop/temperature");
        if (strings.length == 2) {
            inputPath = new Path(strings[0]);
            outputPath = new Path(strings[1]);
        } else if (strings.length != 0) {
            throw new IllegalArgumentException(
                "JobMain accepts either 0 arguments (cluster defaults) or 2 arguments (input, output)"
            );
        }

        job.setInputFormatClass(TextInputFormat.class);
        TextInputFormat.addInputPath(job, inputPath);

        job.setMapperClass(TemperatureMapper.class);
        job.setMapOutputKeyClass(Text.class);
        job.setMapOutputValueClass(LongWritable.class);

        job.setReducerClass(TemperatureReducer.class);
        job.setNumReduceTasks(1);
        job.setOutputKeyClass(Text.class);
        job.setOutputValueClass(Temperature.class);

        job.setOutputFormatClass(TextOutputFormat.class);
        TextOutputFormat.setOutputPath(job, outputPath);

        return job.waitForCompletion(true) ? 0 : 1;
    }

    public static void main(String[] args) throws Exception {
        Configuration configuration = new Configuration();
        System.exit(ToolRunner.run(configuration, new JobMain(), args));
    }
}
